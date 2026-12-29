package remotedevices.mobile.pcs

import android.app.Activity
import android.app.AlertDialog
import android.content.Intent
import android.os.Bundle
import android.view.View
import android.view.ViewGroup
import android.widget.BaseAdapter
import android.widget.Button
import android.widget.ListView
import android.widget.TextView
import remotedevices.link.identity.TrustedPeer
import remotedevices.mobile.PhoneApp
import remotedevices.mobile.R
import remotedevices.mobile.remote.PcActivity
import remotedevices.mobile.share.ShareActivity
import remotedevices.mobile.ui.avoidSystemBars

/** Los PC emparejados. Tocar uno lo abre. */
class PcListActivity : Activity() {
    private val app get() = application as PhoneApp
    private val rows = Rows()
    private var adding: AddPcDialog? = null

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setTitle(R.string.pcs_title)
        setContentView(R.layout.pc_list)
        findViewById<View>(R.id.page).avoidSystemBars()
        findViewById<ListView>(R.id.pcs).run {
            adapter = rows
            emptyView = this@PcListActivity.findViewById(R.id.empty)
            setOnItemClickListener { _, _, row, _ -> PcActivity.open(this@PcListActivity, rows.getItem(row)) }
        }
        findViewById<View>(R.id.add).setOnClickListener {
            adding = AddPcDialog(this, app) {
                refresh()
                PcActivity.open(this, it)
            }.also(AddPcDialog::show)
        }
        findViewById<View>(R.id.share).setOnClickListener { startActivity(Intent(this, ShareActivity::class.java)) }
    }

    override fun onStart() {
        super.onStart()
        refresh()
    }

    override fun onDestroy() {
        adding?.close()
        super.onDestroy()
    }

    private fun refresh() {
        rows.peers = app.pcs.all
        rows.notifyDataSetChanged()
    }

    private fun askToForget(peer: TrustedPeer) {
        AlertDialog.Builder(this)
            .setMessage(getString(R.string.pc_forget_question, peer.name))
            .setPositiveButton(R.string.pc_forget) { _, _ ->
                app.pcs.forget(peer.id)
                refresh()
            }
            .setNegativeButton(R.string.cancel, null)
            .show()
    }

    private inner class Rows : BaseAdapter() {
        var peers: List<TrustedPeer> = emptyList()

        override fun getCount() = peers.size

        override fun getItem(position: Int) = peers[position]

        override fun getItemId(position: Int) = position.toLong()

        override fun getView(position: Int, convertView: View?, parent: ViewGroup): View {
            val row = convertView ?: layoutInflater.inflate(R.layout.pc_row, parent, false)
            val peer = getItem(position)
            row.findViewById<TextView>(R.id.name).text = peer.name
            row.findViewById<TextView>(R.id.address).text = peer.address
            row.findViewById<Button>(R.id.forget).setOnClickListener { askToForget(peer) }
            return row
        }
    }
}
