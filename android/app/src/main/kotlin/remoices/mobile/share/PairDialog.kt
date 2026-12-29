package remoices.mobile.share

import android.annotation.SuppressLint
import android.app.Activity
import android.app.AlertDialog
import android.view.WindowManager
import android.widget.TextView
import android.widget.Toast
import remoices.link.pairing.PairingWindow
import remoices.mobile.PhoneApp
import remoices.mobile.R
import remoices.mobile.ui.Background
import java.io.Closeable

/** Muestra el código para emparejar un equipo, hasta que alguien lo usa o se vence. */
class PairDialog(private val activity: Activity, private val app: PhoneApp) : Closeable {
    // Un diálogo pone el tamaño él mismo: no hay a quién pedirle el del padre.
    @SuppressLint("InflateParams")
    private val page = activity.layoutInflater.inflate(R.layout.pair, null)
    private val before = app.viewers.all
    private val again = Runnable { refresh() }
    private val dialog = AlertDialog.Builder(activity)
        .setTitle(R.string.pair_title)
        .setView(page)
        .setNegativeButton(R.string.cancel, null)
        .setOnDismissListener { end() }
        .create()

    fun show() {
        app.sharing.pairing.open()
        // El código no sale en capturas, ni en la pantalla que se comparte.
        dialog.window?.addFlags(WindowManager.LayoutParams.FLAG_SECURE or WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        dialog.show()
        refresh()
    }

    override fun close() = dialog.dismiss()

    private fun refresh() {
        val offer = app.sharing.pairing.current
        if (offer == null) {
            val isPaired = app.viewers.all != before
            Toast.makeText(activity, if (isPaired) R.string.pair_done else R.string.pair_over, Toast.LENGTH_LONG).show()
            return dialog.dismiss()
        }
        page.findViewById<TextView>(R.id.code).text = offer.code.chunked(4).joinToString(" ")
        page.findViewById<TextView>(R.id.left).text = activity.getString(
            R.string.pair_left,
            (offer.millisecondsLeft + 999) / 1000,
            offer.attemptsLeft,
            PairingWindow.ATTEMPTS,
        )
        Background.main.postDelayed(again, EVERY)
    }

    private fun end() {
        Background.main.removeCallbacks(again)
        app.sharing.pairing.close()
        app.sharing.onChanged()
    }

    private companion object {
        const val EVERY = 500L
    }
}
