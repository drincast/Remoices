package remotedevices.mobile.share

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.Context
import android.content.Intent
import android.graphics.drawable.Icon
import android.os.Build
import remotedevices.mobile.R
import remotedevices.phone.ConnectionNotice

/** La notificación que está siempre mientras se comparte la pantalla. Dice quién la ve y tiene el botón para parar. */
internal class ShareNotice(private val context: Context) : ConnectionNotice {
    private val manager = context.getSystemService(NotificationManager::class.java)
    private var peerName: String? = null
    private var isOver = false

    init {
        manager.createNotificationChannel(
            NotificationChannel(CHANNEL, context.getString(R.string.share_channel), NotificationManager.IMPORTANCE_HIGH).apply {
                setSound(null, null)
                lockscreenVisibility = Notification.VISIBILITY_PUBLIC
            },
        )
    }

    /** Sin nadie conectado todavía. */
    val waiting: Notification get() = build(context.getString(R.string.share_notice), context.getString(R.string.share_notice_waiting))

    @Synchronized
    override fun show(peerName: String): Boolean {
        if (isOver || !canShow(context)) return false
        this.peerName = peerName
        refresh()
        return true
    }

    @Synchronized
    override fun hide() {
        peerName = null
        refresh()
    }

    /** Lo pone al día: también dice si pueden manejar el móvil, y eso cambia sin que nadie entre ni salga. */
    @Synchronized
    fun refresh() {
        if (isOver) return
        val name = peerName ?: return manager.notify(ID, waiting)
        val what = if (HandsService.isOn) R.string.share_notice_control else R.string.share_notice_watch
        manager.notify(ID, build(context.getString(what, name), context.getString(R.string.share_notice_stop_help)))
    }

    /** Ya no se comparte: el sistema quita la notificación y no debe volver. */
    @Synchronized
    fun end() {
        isOver = true
    }

    private fun build(title: String, text: String): Notification {
        val open = Intent(context, ShareActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP)
        val stop = Intent(context, ShareService::class.java).setAction(ShareService.STOP)
        val icon = Icon.createWithResource(context, R.drawable.share)
        return Notification.Builder(context, CHANNEL)
            .setSmallIcon(icon)
            .setContentTitle(title)
            .setContentText(text)
            .setStyle(Notification.BigTextStyle().bigText(text))
            .setOngoing(true)
            .setContentIntent(PendingIntent.getActivity(context, 0, open, PendingIntent.FLAG_IMMUTABLE))
            .addAction(
                Notification.Action.Builder(
                    icon,
                    context.getString(R.string.share_stop),
                    PendingIntent.getService(context, 0, stop, PendingIntent.FLAG_IMMUTABLE),
                ).build(),
            )
            .apply {
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
                    setForegroundServiceBehavior(Notification.FOREGROUND_SERVICE_IMMEDIATE)
                }
            }
            .build()
    }

    companion object {
        const val ID = 1
        private const val CHANNEL = "sharing"

        /** Si la persona dejó que la app muestre este aviso. Sin él no se comparte. */
        fun canShow(context: Context): Boolean {
            val manager = context.getSystemService(NotificationManager::class.java)
            return manager.areNotificationsEnabled() &&
                manager.getNotificationChannel(CHANNEL)?.importance != NotificationManager.IMPORTANCE_NONE
        }
    }
}
