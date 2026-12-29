package remotedevices.mobile.share

import android.Manifest
import android.app.Activity
import android.app.AlertDialog
import android.content.ActivityNotFoundException
import android.content.Intent
import android.content.pm.PackageManager
import android.media.projection.MediaProjectionConfig
import android.media.projection.MediaProjectionManager
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import android.view.View
import android.widget.Button
import android.widget.CompoundButton
import android.widget.LinearLayout
import android.widget.TextView
import remotedevices.link.identity.TrustedPeer
import remotedevices.mobile.PhoneApp
import remotedevices.mobile.R
import remotedevices.mobile.ui.Background
import remotedevices.mobile.ui.avoidSystemBars

/** Compartir la pantalla de este móvil: empezar, parar, quién puede verla y si además puede manejarla. */
class ShareActivity : Activity() {
    private val app get() = application as PhoneApp
    private val network by lazy { LocalNetwork(this) }
    private val watcher = ::refresh
    private var pairing: PairDialog? = null

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setTitle(R.string.share_title)
        setContentView(R.layout.share)
        findViewById<View>(R.id.page).avoidSystemBars()
        findViewById<View>(R.id.share).setOnClickListener { if (isSharing) ShareService.stop(this) else begin() }
        findViewById<View>(R.id.pair).setOnClickListener { pairing = PairDialog(this, app).also(PairDialog::show) }
        findViewById<View>(R.id.control).setOnClickListener { control() }
    }

    override fun onStart() {
        super.onStart()
        app.sharing.onChanged = watcher
        HandsService.watchers += watcher
        refresh()
    }

    override fun onStop() {
        app.sharing.onChanged = {}
        HandsService.watchers -= watcher
        // Con la app detrás nadie mira el código.
        pairing?.close()
        super.onStop()
    }

    override fun onRequestPermissionsResult(request: Int, permissions: Array<out String>, results: IntArray) {
        if (results.firstOrNull() == PackageManager.PERMISSION_GRANTED) askToCapture() else explainNotice()
    }

    override fun onActivityResult(request: Int, result: Int, data: Intent?) {
        if (request == CAPTURE && result == RESULT_OK && data != null) ShareService.start(this, result, data)
    }

    private val isSharing get() = app.sharing.host != null

    /** Primero el aviso, después la pregunta de Android: sin poder avisar no se comparte. */
    private fun begin() = when {
        ShareNotice.canShow(this) -> askToCapture()
        Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU &&
            checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS) != PackageManager.PERMISSION_GRANTED ->
            requestPermissions(arrayOf(Manifest.permission.POST_NOTIFICATIONS), NOTICE)
        else -> explainNotice()
    }

    private fun askToCapture() {
        val manager = getSystemService(MediaProjectionManager::class.java)
        val question = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.UPSIDE_DOWN_CAKE) {
            manager.createScreenCaptureIntent(MediaProjectionConfig.createConfigForDefaultDisplay())
        } else {
            manager.createScreenCaptureIntent()
        }
        startActivityForResult(question, CAPTURE)
    }

    private fun explainNotice() {
        AlertDialog.Builder(this)
            .setMessage(R.string.share_needs_notice)
            .setPositiveButton(R.string.open_settings) { _, _ ->
                open(Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS).putExtra(Settings.EXTRA_APP_PACKAGE, packageName))
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
    }

    /** Encenderlo solo se puede en los ajustes de Android, y a mano. Apagarlo, desde aquí. */
    private fun control() {
        val service = HandsService.current
        if (service != null) {
            service.disableSelf()
            return
        }
        refresh() // El interruptor se movió solo al tocarlo, y todavía no hay permiso.
        AlertDialog.Builder(this)
            .setTitle(R.string.control)
            .setMessage(
                getString(R.string.control_meaning) + "\n\n" + getString(R.string.control_steps) +
                    if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
                        "\n\n" + getString(R.string.control_restricted)
                    } else {
                        "\n\n" + getString(R.string.control_no_typing)
                    },
            )
            .setPositiveButton(R.string.open_settings) { _, _ -> open(Intent(Settings.ACTION_ACCESSIBILITY_SETTINGS)) }
            .setNegativeButton(R.string.cancel, null)
            .show()
    }

    private fun open(settings: Intent) = try {
        startActivity(settings)
    } catch (_: ActivityNotFoundException) {
        // Algún fabricante no tiene esa página, pero todos tienen la principal.
        startActivity(Intent(Settings.ACTION_SETTINGS))
    }

    private fun refresh() {
        val host = app.sharing.host
        val watching = host?.activePeer
        findViewById<Button>(R.id.share).setText(if (host == null) R.string.share_title else R.string.share_stop)
        findViewById<TextView>(R.id.status).text = when {
            host == null -> getString(app.sharing.problem ?: R.string.share_help)
            watching != null -> getString(if (HandsService.isOn) R.string.share_notice_control else R.string.share_notice_watch, watching)
            else -> network.addresses().let {
                if (it.isEmpty()) getString(R.string.share_no_network) else getString(R.string.share_address, it.joinToString("\n"))
            }
        }
        // Mientras alguien mira no se empareja a nadie más: podría hacerlo él.
        findViewById<View>(R.id.pair).visibility = if (host != null && watching == null) View.VISIBLE else View.GONE
        findViewById<CompoundButton>(R.id.control).isChecked = HandsService.isOn
        showViewers(app.viewers.all)
    }

    private fun showViewers(viewers: List<TrustedPeer>) {
        findViewById<View>(R.id.viewers_title).visibility = if (viewers.isEmpty()) View.GONE else View.VISIBLE
        val list = findViewById<LinearLayout>(R.id.viewers)
        list.removeAllViews()
        for (viewer in viewers) {
            val row = layoutInflater.inflate(R.layout.pc_row, list, false)
            row.findViewById<TextView>(R.id.name).text = viewer.name
            row.findViewById<View>(R.id.address).visibility = View.GONE
            row.findViewById<View>(R.id.forget).setOnClickListener { askToForget(viewer) }
            list.addView(row)
        }
    }

    private fun askToForget(viewer: TrustedPeer) {
        AlertDialog.Builder(this)
            .setMessage(getString(R.string.viewer_forget_question, viewer.name))
            .setPositiveButton(R.string.pc_forget) { _, _ ->
                val host = app.sharing.host
                // Si está conectado también lo corta, y eso toca la red.
                Background.run({ host?.revoke(viewer.id) ?: app.viewers.forget(viewer.id) }) { refresh() }
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
    }

    private companion object {
        const val CAPTURE = 1
        const val NOTICE = 2
    }
}
