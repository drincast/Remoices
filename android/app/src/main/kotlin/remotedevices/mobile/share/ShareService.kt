package remotedevices.mobile.share

import android.app.Service
import android.content.Context
import android.content.Intent
import android.content.pm.ServiceInfo
import android.media.projection.MediaProjection
import android.media.projection.MediaProjectionManager
import android.os.Build
import android.os.IBinder
import remotedevices.mobile.PhoneApp
import remotedevices.mobile.R
import remotedevices.mobile.ui.Background
import remotedevices.mobile.ui.explain
import remotedevices.phone.PhoneHost
import remotedevices.phone.PhoneHostOptions
import remotedevices.phone.input.InputFeature
import remotedevices.phone.screen.ScreenFeature
import java.io.IOException

/**
 * Comparte la pantalla mientras vive, y con ella se acaba todo: la captura, la conexión y la espera de otras. Empieza solo
 * con el permiso que Android acaba de pedirle a la persona, que sirve para una vez.
 */
class ShareService : Service() {
    private val app get() = application as PhoneApp
    private val notice by lazy { ShareNotice(this) }
    private var projection: MediaProjection? = null
    private var screen: ProjectedScreen? = null
    private var host: PhoneHost? = null
    private val refresh = { notice.refresh() }
    private var isOver = false

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        if (intent == null || intent.action == STOP) stopSelf() else if (projection == null) begin(intent)
        return START_NOT_STICKY
    }

    override fun onDestroy() {
        isOver = true
        HandsService.watchers -= refresh
        notice.end()
        app.sharing.end()
        val (host, screen, projection) = Triple(host, screen, projection)
        Background.run({
            host?.close()
            screen?.close()
            projection?.stop()
        }) {}
        super.onDestroy()
    }

    private fun begin(intent: Intent) {
        // El aviso va primero: Android no deja capturar sin él.
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
            startForeground(ShareNotice.ID, notice.waiting, ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION)
        } else {
            startForeground(ShareNotice.ID, notice.waiting)
        }
        HandsService.watchers += refresh
        val source = try {
            capture(intent)
        } catch (_: RuntimeException) {
            // El permiso ya se había usado, o este móvil no deja capturar.
            return fail(R.string.share_failed)
        }
        Background.run({ open(source) }) { result ->
            result.fold(::ready) { error -> fail(if (error is IOException) R.string.share_port_busy else explain(error)) }
        }
    }

    private fun fail(problem: Int) {
        app.sharing.fail(problem)
        stopSelf()
    }

    private fun capture(intent: Intent): ProjectedScreen {
        val manager = getSystemService(MediaProjectionManager::class.java)
        val opened = checkNotNull(manager.getMediaProjection(intent.getIntExtra(RESULT, 0), consent(intent)))
        projection = opened
        opened.registerCallback(
            object : MediaProjection.Callback() {
                // La persona paró desde el sistema, o se bloqueó el móvil en los Android más nuevos.
                override fun onStop() = stopSelf()
            },
            Background.main,
        )
        return ProjectedScreen(this, opened).also { screen = it }
    }

    /** Lee la clave y abre el puerto, y las dos cosas pueden tardar. */
    private fun open(source: ProjectedScreen) = PhoneHost(
        PhoneHostOptions(
            app.deviceName,
            app.identity,
            app.viewers,
            app.sharing.pairing,
            notice,
            listOf({ ScreenFeature(it, source) }, { InputFeature(it, AccessibilityHands(source::size)) }),
            admits = LocalNetwork(this)::admits,
        ),
    )

    private fun ready(opened: PhoneHost) {
        if (isOver) return Background.run(opened::close) {}
        host = opened
        opened.onChanged = { Background.main.post { app.sharing.onChanged() } }
        opened.start()
        app.sharing.begin(opened)
    }

    @Suppress("DEPRECATION") // El que lo reemplaza no está en los Android viejos.
    private fun consent(intent: Intent): Intent = checkNotNull(intent.getParcelableExtra(CONSENT))

    companion object {
        const val STOP = "stop"
        private const val RESULT = "result"
        private const val CONSENT = "consent"

        /** @param consent Lo que devolvió la pregunta de Android. */
        fun start(context: Context, result: Int, consent: Intent) {
            context.startForegroundService(Intent(context, ShareService::class.java).putExtra(RESULT, result).putExtra(CONSENT, consent))
        }

        fun stop(context: Context) {
            context.stopService(Intent(context, ShareService::class.java))
        }
    }
}
