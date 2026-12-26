package com.karaman.arizaasistani.model3d;

import android.app.Activity;
import android.content.Intent;
import android.content.res.Configuration;
import android.os.Build;
import android.os.Bundle;
import android.view.KeyEvent;
import android.view.MotionEvent;
import android.view.View;
import android.view.Window;
import android.view.WindowInsets;
import android.view.WindowInsetsController;
import android.view.WindowManager;

import com.unity3d.player.UnityPlayerForActivityOrService;
import com.unity3d.player.UnityPlayerForActivityOrService.MemoryUsage;

/**
 * 3D ekranı. Unity'nin UnityPlayerActivity'sinden farkı: oynatıcıyı kendisi kurup kapatmaz, ModelHost'tan ödünç alır.
 * Kapanınca oynatıcı hazır bekler. Parça ya da oyun, ekranı açan Intent'in ekstralarındadır (C#: Istek).
 */
public final class ModelActivity extends Activity {

    private UnityPlayerForActivityOrService player;

    @Override
    protected void onCreate(Bundle savedInstanceState) {
        requestWindowFeature(Window.FEATURE_NO_TITLE);
        super.onCreate(savedInstanceState);
        hideSystemBars();
        player = ModelHost.attach(this);
        setContentView(player.getFrameLayout());
        player.getFrameLayout().requestFocus();
    }

    @Override
    protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
        ModelHost.newRequest();
    }

    @Override
    protected void onResume() {
        super.onResume();
        player.onResume();
        // Unity odak gelmeden çizmeye başlamıyor; pencere odağı ~0,1 s sonra geliyor, beklenmez.
        player.windowFocusChanged(true);
    }

    @Override
    protected void onPause() {
        super.onPause();
        player.onPause();
    }

    @Override
    protected void onStop() {
        super.onStop();
        if (isFinishing()) ModelHost.detach(this); // onPause'da değil: kapanış geçişinde son kare görünmeye devam etsin
    }

    @Override
    protected void onDestroy() {
        ModelHost.detach(this);
        super.onDestroy();
    }

    @Override
    public void onWindowFocusChanged(boolean hasFocus) {
        super.onWindowFocusChanged(hasFocus);
        if (hasFocus) hideSystemBars();
        player.windowFocusChanged(hasFocus);
    }

    @Override
    public void onConfigurationChanged(Configuration newConfig) {
        super.onConfigurationChanged(newConfig);
        player.configurationChanged(newConfig);
    }

    @Override
    public void onLowMemory() {
        super.onLowMemory();
        player.onTrimMemory(MemoryUsage.Critical);
    }

    // Dokunuşlar ve tuşlar Unity'ye gider. Geri tuşu gitmez: Unity meşgulken de ekran hemen kapansın.
    @Override public boolean onTouchEvent(MotionEvent event)         { return player.getFrameLayout().onTouchEvent(event); }
    @Override public boolean onGenericMotionEvent(MotionEvent event) { return player.getFrameLayout().onGenericMotionEvent(event); }

    @Override
    public boolean onKeyDown(int keyCode, KeyEvent event) {
        return keyCode == KeyEvent.KEYCODE_BACK ? super.onKeyDown(keyCode, event)
                : player.getFrameLayout().onKeyDown(keyCode, event);
    }

    @Override
    public boolean onKeyUp(int keyCode, KeyEvent event) {
        return keyCode == KeyEvent.KEYCODE_BACK ? super.onKeyUp(keyCode, event)
                : player.getFrameLayout().onKeyUp(keyCode, event);
    }

    /** Unity'nin tam ekran ayarıyla aynı (Unity bunu yalnızca kendi Activity'sinde yapıyor). */
    private void hideSystemBars() {
        Window window = getWindow();
        window.setFlags(WindowManager.LayoutParams.FLAG_FULLSCREEN, WindowManager.LayoutParams.FLAG_FULLSCREEN);
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.P) {
            WindowManager.LayoutParams params = window.getAttributes();
            params.layoutInDisplayCutoutMode = Build.VERSION.SDK_INT >= Build.VERSION_CODES.R
                    ? WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_ALWAYS
                    : WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES;
            window.setAttributes(params);
        }
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
            window.setDecorFitsSystemWindows(false);
            WindowInsetsController controller = window.getDecorView().getWindowInsetsController();
            if (controller == null) return;
            controller.hide(WindowInsets.Type.systemBars());
            controller.setSystemBarsBehavior(WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
        } else {
            window.getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY
                    | View.SYSTEM_UI_FLAG_FULLSCREEN | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_LAYOUT_STABLE
                    | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION);
        }
    }
}
