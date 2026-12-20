package com.slp.vp2companion

import android.content.Context
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.graphics.Canvas
import android.graphics.Paint
import android.graphics.Rect
import android.graphics.Typeface
import android.util.AttributeSet
import android.view.View
import com.slp.navlink.Align
import com.slp.navlink.DrawKind
import com.slp.navlink.DrawOp
import com.slp.navlink.Layout
import java.io.IOException
import androidx.core.graphics.createBitmap

/**
 * Replays a NavLink draw list (the same ops the unit's GraphicsContext would get: rectangles, lines, PNG
 * icons, text) into an exact 400x240 bitmap, then shows it scaled to the view width. The bitmap itself is
 * what the frame experiments encode, so sizes are for the real 400x240 frame.
 */
class DashboardPreviewView @JvmOverloads constructor(context: Context, attrs: AttributeSet? = null) : View(context, attrs) {
    val frame: Bitmap = createBitmap(Layout.WIDTH, Layout.HEIGHT)
    private val canvas = Canvas(frame)
    private val icons = HashMap<String, Bitmap?>()
    private val fill = Paint()
    private val text = Paint(Paint.ANTI_ALIAS_FLAG).apply { typeface = Typeface.create("sans-serif-condensed", Typeface.NORMAL) }
    private val scaled = Paint(Paint.FILTER_BITMAP_FLAG)
    private val src = Rect(0, 0, Layout.WIDTH, Layout.HEIGHT)
    private val dst = Rect()

    fun render(ops: List<DrawOp>) {
        for (o in ops) {
            when (o.kind) {
                DrawKind.Rect -> {
                    fill.color = o.color.toInt()
                    canvas.drawRect(o.x.toFloat(), o.y.toFloat(), (o.x + o.w).toFloat(), (o.y + o.h).toFloat(), fill)
                }
                DrawKind.Line -> {
                    fill.color = o.color.toInt()
                    canvas.drawLine(o.x + 0.5f, o.y + 0.5f, o.w + 0.5f, o.h + 0.5f, fill)
                }
                DrawKind.Image -> icon(o.image)?.let { canvas.drawBitmap(it, null, Rect(o.x, o.y, o.x + o.w, o.y + o.h), null) }
                DrawKind.Text -> {
                    text.color = o.color.toInt()
                    text.textSize = o.fontPx.toFloat()
                    val fm = text.fontMetrics
                    // Line box of height px starting at y (as in the mock-up renderer); glyphs centred in it.
                    val baseline = o.y + (o.fontPx - (fm.descent - fm.ascent)) / 2f - fm.ascent
                    val (x, align) = when (o.align) {
                        Align.Left -> o.x.toFloat() to Paint.Align.LEFT
                        Align.Center -> o.x + o.w / 2f to Paint.Align.CENTER
                        Align.Right -> (o.x + o.w).toFloat() to Paint.Align.RIGHT
                    }
                    text.textAlign = align
                    canvas.drawText(o.text, x, baseline, text)
                }
            }
        }
        invalidate()
    }

    private fun icon(key: String): Bitmap? = icons.getOrPut(key) {
        try {
            context.assets.open("icons/$key.png").use { BitmapFactory.decodeStream(it) }
        } catch (e: IOException) {
            null
        }
    }

    override fun onMeasure(widthMeasureSpec: Int, heightMeasureSpec: Int) {
        val w = MeasureSpec.getSize(widthMeasureSpec)
        setMeasuredDimension(w, w * Layout.HEIGHT / Layout.WIDTH)
    }

    override fun onDraw(c: Canvas) {
        dst.set(0, 0, width, height)
        c.drawBitmap(frame, src, dst, scaled)
    }
}
