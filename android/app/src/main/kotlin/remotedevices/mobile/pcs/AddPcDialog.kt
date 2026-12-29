package remotedevices.mobile.pcs

import android.app.Activity
import android.app.AlertDialog
import android.view.View
import android.view.WindowManager
import android.widget.EditText
import android.widget.TextView
import remotedevices.link.LinkException
import remotedevices.link.LinkProblem
import remotedevices.link.identity.TrustedPeer
import remotedevices.link.pairing.PairingCode
import remotedevices.mobile.PhoneApp
import remotedevices.mobile.R
import remotedevices.mobile.ui.Background
import remotedevices.mobile.ui.explain
import remotedevices.pc.Attempt
import remotedevices.pc.PcAddress
import java.io.Closeable

/** Pide la dirección y el código que muestra un PC, y se empareja con él. */
class AddPcDialog(activity: Activity, private val app: PhoneApp, private val paired: (TrustedPeer) -> Unit) : Closeable {
    private val page = activity.layoutInflater.inflate(R.layout.add_pc, null)
    private val address = page.findViewById<EditText>(R.id.address)
    private val code = page.findViewById<EditText>(R.id.code)
    private val status = page.findViewById<TextView>(R.id.status)
    private var attempt: Attempt? = null
    private val dialog = AlertDialog.Builder(activity)
        .setTitle(R.string.pcs_add)
        .setView(page)
        .setPositiveButton(R.string.add_pair, null)
        .setNegativeButton(R.string.cancel, null)
        .setOnDismissListener { cancel() }
        .create()

    fun show() {
        dialog.window?.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE)
        dialog.show()
        // Puesto aquí para que el botón no cierre el diálogo: puede haber que corregir algo.
        button.setOnClickListener { pair() }
        code.setOnEditorActionListener { _, _, _ ->
            pair()
            true
        }
    }

    override fun close() = dialog.dismiss()

    private val button get() = dialog.getButton(AlertDialog.BUTTON_POSITIVE)

    private fun pair() {
        if (attempt != null) return
        val where = PcAddress.parse(address.text.toString()) ?: return status.setText(R.string.add_bad_address)
        val typed = PairingCode.parse(code.text.toString()) ?: return status.setText(R.string.add_bad_code)
        val mine = Attempt()
        attempt = mine
        lock(true)
        status.setText(R.string.add_working)
        Background.run({ app.connector.pair(where, typed, mine) }) { result ->
            if (attempt !== mine) return@run // se canceló
            attempt = null
            lock(false)
            result.fold(
                {
                    dialog.dismiss()
                    paired(it)
                },
                {
                    status.setText(explain(it))
                    if (it is LinkException && it.problem == LinkProblem.WRONG_CODE) code.text.clear()
                },
            )
        }
    }

    private fun lock(working: Boolean) = listOf<View>(address, code, button).forEach { it.isEnabled = !working }

    private fun cancel() {
        // Cerrar una conexión toca la red, y eso no se hace en el hilo de la vista.
        attempt?.let { Background.run(it::close) {} }
        attempt = null
    }
}
