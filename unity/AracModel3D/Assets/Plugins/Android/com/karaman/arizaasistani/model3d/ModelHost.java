package com.karaman.arizaasistani.model3d;

import android.content.Context;
import android.graphics.PixelFormat;
import android.graphics.Point;
import android.hardware.HardwareBuffer;
import android.hardware.display.DisplayManager;
import android.media.Image;
import android.media.ImageReader;
import android.os.Handler;
import android.os.HandlerThread;
import android.os.Looper;
import android.view.Display;
import android.view.ViewGroup;
import android.widget.FrameLayout;

import com.unity3d.player.UnityPlayer;
import com.unity3d.player.UnityPlayerForActivityOrService;

/**
 * 3D ekranının tek Unity oynatıcısı (":Unity" süreci).
 *
 * Oynatıcı ekrana (ModelActivity) değil sürece aittir: ekran açılmadan hazırlanır (ModelService), ekran kapanınca
 * kapanmaz. Böylece "3D modelde göster" motorun açılmasını ve sahnenin ilk hazırlığını beklemez.
 *
 * Ekran yokken Unity görünmeyen bir yüzeye (ImageReader) çizer; sahne, gölgelendiriciler ve yazılar öyle hazırlanır.
 * Sahne hazır olunca (C#: AcilisAkisi → sceneReady) küçük bir yüzeye geçirilip duraklatılır: işlemci harcamaz, ekran
 * boyutundaki tamponları da bellekte tutmaz.
 *
 * sceneReady dışındaki yöntemler yalnızca ana iş parçacığında çağrılır.
 */
public final class ModelHost {

    /** Ekrandaki isteğin numarası, ekran yoksa 0. C# her karede okur: değişince sahneyi yeniler ya da isteği uygular. */
    public static volatile int requestId;

    /** Beklerken kullanılan yüzey ekranın 1/20'si: en-boy oranı aynı kalır, kamera kadrajı bozulmaz. */
    private static final int PARKED_SCALE = 20;
    /** Unity'nin yeni yüzeye geçmesi (eski tamponları bırakması) için birkaç kare. */
    private static final int PARK_MS = 200;
    /** Sahne beklenmedik bir hatayla hazır olamazsa Unity görünmeden çizmeyi sürdürüp pil harcamasın. */
    private static final int PREPARE_LIMIT_MS = 20_000;

    private static final Handler MAIN = new Handler(Looper.getMainLooper());

    private static int lastRequestId;
    private static UnityPlayerForActivityOrService player;
    private static volatile ModelActivity screen; // Unity iş parçacığı da okur
    private static boolean keepAlive;
    private static ImageReader offscreen;
    private static Handler offscreenHandler;

    private ModelHost() { }

    /** Ekrandaki isteğin (ModelActivity'yi açan Intent) metin ekstrası; ekran ya da ekstra yoksa null. C# çağırır. */
    public static String extra(String key) {
        ModelActivity s = screen;
        return s != null ? s.getIntent().getStringExtra(key) : null;
    }

    /** "Uygulamaya dön" düğmesi (C#). */
    public static void close() {
        ModelActivity s = screen;
        if (s != null) s.finish();
    }

    /** C#: sahne yüklendi, ısıtıldı, istek bekliyor. Ekran hâlâ yoksa oynatıcı duraklatılır. */
    public static void sceneReady() {
        MAIN.post(ModelHost::park);
    }

    /** ModelService bağlandı: oynatıcıyı (yoksa) ekran açılmadan hazırla, ekran kapanınca da açık tut. */
    static void prepare(Context context) {
        keepAlive = true;
        if (player != null) return;
        createPlayer(context);
        startOffscreen();
    }

    /** ModelService kapandı (uygulama kapanıyor): ekranda 3D yoksa oynatıcıyı ve süreci kapat. */
    static void release() {
        keepAlive = false;
        if (player != null && screen == null) player.destroy();
    }

    /** Ekran açılıyor: oynatıcı bu ekrana geçer (hazır değilse kurulur) ve yeni bir istek başlar. */
    static UnityPlayerForActivityOrService attach(ModelActivity activity) {
        if (player == null) createPlayer(activity);
        else stopOffscreen();
        removeFromParent();
        screen = activity;
        UnityPlayer.currentActivity = activity;
        newRequest();
        return player;
    }

    static void newRequest() {
        requestId = ++lastRequestId;
    }

    /** Ekran kapandı: sahne görünmeyen yüzeyde temiz hâline döner (C#), sonraki açılış için hazır bekler. */
    static void detach(ModelActivity activity) {
        if (screen != activity) return; // yerini yeni bir ekran aldı
        screen = null;
        requestId = 0;
        UnityPlayer.currentActivity = null;
        removeFromParent();
        if (keepAlive) startOffscreen();
        else player.destroy(); // kendi sürecini de sonlandırır
    }

    /**
     * Uygulama Context'iyle: Activity verilseydi Unity o ekran kapanırken motoru da kapatırdı ve ekran bellekte kalırdı.
     * Unity'nin Activity'ye bağlı yaptığı işleri (tam ekran, geri tuşu) ModelActivity kendisi yapar.
     */
    private static void createPlayer(Context context) {
        player = new UnityPlayerForActivityOrService(context.getApplicationContext());
    }

    private static void removeFromParent() {
        FrameLayout view = player.getFrameLayout();
        if (view.getParent() != null) ((ViewGroup) view.getParent()).removeView(view);
    }

    /** Ekranla aynı boyutta: yazı boyutları ve harf dokuları ekran yüksekliğine göre hazırlanıyor. */
    private static void startOffscreen() {
        drawOffscreen(1);
        player.resume();
        player.windowFocusChanged(true); // odak yoksa Unity çizmez
        ImageReader surface = offscreen;
        MAIN.postDelayed(() -> {
            if (offscreen == surface) park();
        }, PREPARE_LIMIT_MS);
    }

    /** Oynatıcıyı küçük yüzeye geçirip duraklatır. Bu arada ekran açıldıysa bir şey yapmaz. */
    private static void park() {
        if (offscreen == null) return;
        drawOffscreen(PARKED_SCALE);
        ImageReader parked = offscreen;
        MAIN.postDelayed(() -> {
            if (offscreen == parked) player.pause();
        }, PARK_MS);
    }

    private static void stopOffscreen() {
        ImageReader old = offscreen;
        offscreen = null;
        player.displayChanged(0, null); // yüzey yeniden ekranın SurfaceView'ından gelir
        closeLater(old);
    }

    private static void drawOffscreen(int scale) {
        if (offscreenHandler == null) {
            // Ayrı iş parçacığı: ana iş parçacığı Unity'yi beklerken Unity de boş görüntü tamponu beklemesin.
            HandlerThread thread = new HandlerThread("UnityOffscreen");
            thread.start();
            offscreenHandler = new Handler(thread.getLooper());
        }
        ImageReader old = offscreen;
        Point size = displaySize(player.getContext());
        offscreen = createReader(size.x / scale, size.y / scale);
        player.displayChanged(0, offscreen.getSurface());
        closeLater(old);
    }

    /** Çizilen görüntüleri okumadan atan yüzey (API 29+; MainActivity eski sürümlerde hazırlık istemez). */
    private static ImageReader createReader(int width, int height) {
        ImageReader reader = ImageReader.newInstance(width, height, PixelFormat.RGBA_8888, 2,
                HardwareBuffer.USAGE_GPU_COLOR_OUTPUT | HardwareBuffer.USAGE_GPU_SAMPLED_IMAGE);
        reader.setOnImageAvailableListener(r -> {
            Image image = r.acquireLatestImage();
            if (image != null) image.close();
        }, offscreenHandler);
        return reader;
    }

    /** Unity uzun bir karenin içindeyse displayChanged beklemeyi bırakmış olabilir; eski yüzey hemen kapatılmaz. */
    private static void closeLater(ImageReader reader) {
        if (reader != null) offscreenHandler.postDelayed(reader::close, 5000);
    }

    private static Point displaySize(Context context) {
        Point size = new Point();
        context.getSystemService(DisplayManager.class).getDisplay(Display.DEFAULT_DISPLAY).getRealSize(size);
        return new Point(Math.min(size.x, size.y), Math.max(size.x, size.y)); // ekran dikey
    }
}
