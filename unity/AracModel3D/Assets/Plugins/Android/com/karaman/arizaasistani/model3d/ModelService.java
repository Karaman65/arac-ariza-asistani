package com.karaman.arizaasistani.model3d;

import android.app.Service;
import android.content.Intent;
import android.os.Binder;
import android.os.IBinder;

/**
 * Uygulama açıkken Unity'yi hazır tutar. MainActivity ilk ekranı çizildikten sonra bağlanır, kapanırken bağı koparır.
 * Bağlı servis olduğu için sürecin önceliği uygulamanınkini izler: uygulama arka plandayken sistem bellek isterse bu
 * süreci kapatabilir; o zaman 3D ekranı ilk açılıştaki gibi kendi başına açılır.
 */
public final class ModelService extends Service {

    @Override
    public IBinder onBind(Intent intent) {
        ModelHost.prepare(this);
        return new Binder();
    }

    @Override
    public void onDestroy() {
        super.onDestroy();
        ModelHost.release();
    }
}
