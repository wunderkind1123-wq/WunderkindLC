package uz.wunderkind.callrec

import android.content.Context
import android.graphics.Color
import android.graphics.PixelFormat
import android.graphics.Typeface
import android.graphics.drawable.GradientDrawable
import android.os.Handler
import android.os.Looper
import android.view.Gravity
import android.view.View
import android.view.WindowManager
import android.widget.LinearLayout
import android.widget.TextView

/** Small card shown over the dialer while the phone rings: who is calling according to the CRM. */
class CallerIdOverlay(private val ctx: Context) {
    private val wm = ctx.getSystemService(WindowManager::class.java)
    private var view: View? = null
    private val main = Handler(Looper.getMainLooper())

    fun show(number: String, info: LeadInfo?) {
        hide()
        val dp = ctx.resources.displayMetrics.density
        val card = LinearLayout(ctx).apply {
            orientation = LinearLayout.VERTICAL
            setPadding((16 * dp).toInt(), (12 * dp).toInt(), (16 * dp).toInt(), (12 * dp).toInt())
            background = GradientDrawable().apply { cornerRadius = 18 * dp; setColor(Color.argb(240, 255, 255, 255)) }
            elevation = 12 * dp
        }
        fun text(s: String, size: Float, color: Int, bold: Boolean = false) = TextView(ctx).apply {
            text = s; textSize = size; setTextColor(color); if (bold) typeface = Typeface.DEFAULT_BOLD
        }
        card.addView(text("Wunderkind CRM", 11f, Color.parseColor("#8E8E93")))
        if (info == null) {
            card.addView(text("Yangi raqam", 18f, Color.BLACK, bold = true))
            card.addView(text("$number — CRM'da lid topilmadi", 13f, Color.parseColor("#3C3C43")))
        } else {
            card.addView(text(info.name, 18f, Color.BLACK, bold = true))
            val line = listOfNotNull(info.stage, info.course).joinToString(" · ")
            if (line.isNotBlank()) card.addView(text(line, 13f, Color.parseColor("#007AFF")))
            info.lastNote?.let { card.addView(text("Oxirgi izoh: $it", 13f, Color.parseColor("#3C3C43"))) }
        }
        card.setOnClickListener { hide() }

        val lp = WindowManager.LayoutParams(
            WindowManager.LayoutParams.MATCH_PARENT,
            WindowManager.LayoutParams.WRAP_CONTENT,
            WindowManager.LayoutParams.TYPE_APPLICATION_OVERLAY,
            WindowManager.LayoutParams.FLAG_NOT_FOCUSABLE or WindowManager.LayoutParams.FLAG_LAYOUT_IN_SCREEN,
            PixelFormat.TRANSLUCENT,
        ).apply {
            gravity = Gravity.TOP
            y = (90 * dp).toInt()
            horizontalMargin = 0.04f
        }
        runCatching { wm.addView(card, lp); view = card }
        main.postDelayed({ hide() }, 20_000)
    }

    fun hide() {
        main.removeCallbacksAndMessages(null)
        view?.let { runCatching { wm.removeView(it) } }
        view = null
    }
}
