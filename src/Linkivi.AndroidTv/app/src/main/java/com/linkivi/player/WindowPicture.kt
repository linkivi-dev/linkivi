package com.linkivi.player

import android.app.Activity
import android.graphics.Bitmap
import android.os.Handler
import android.os.Looper
import android.util.Base64
import android.view.PixelCopy
import java.io.ByteArrayOutputStream

/**
 * The image of what the app shows now, videos included (players.md, rule 47): the window is copied straight to a small picture, given once
 * to the page and never written on the device.
 */
class WindowPicture(private val activity: Activity) {
    @Volatile
    private var image = ""

    /** Asks for the image, its longest side at most [side] pixels. */
    fun take(side: Int) {
        image = ""
        activity.runOnUiThread {
            runCatching {
                val view = activity.window.decorView
                val (width, height) = PictureSize.of(view.width, view.height, side)
                val picture = Bitmap.createBitmap(width, height, Bitmap.Config.ARGB_8888)
                PixelCopy.request(
                    activity.window,
                    picture,
                    { result -> if (result == PixelCopy.SUCCESS) encode(picture) else image = FAILED },
                    Handler(Looper.getMainLooper()),
                )
            }.onFailure { image = FAILED }
        }
    }

    /** The JPEG in base64, once; "" while it is not ready, "-" after a failure. */
    fun taken(): String {
        val ready = image
        if (ready.isNotEmpty()) image = ""
        return ready
    }

    private fun encode(picture: Bitmap) {
        Thread {
            image = runCatching {
                val bytes = ByteArrayOutputStream()
                picture.compress(Bitmap.CompressFormat.JPEG, QUALITY, bytes)
                picture.recycle()
                Base64.encodeToString(bytes.toByteArray(), Base64.NO_WRAP)
            }.getOrDefault(FAILED)
        }.start()
    }

    private companion object {
        const val FAILED = "-"
        const val QUALITY = 75
    }
}

/** The size of the image given: the window's, its longest side brought down to a limit, never made larger. */
object PictureSize {
    fun of(width: Int, height: Int, side: Int): Pair<Int, Int> {
        val ratio = minOf(1.0, side.toDouble() / maxOf(width, height))
        return Math.round(width * ratio).toInt() to Math.round(height * ratio).toInt()
    }
}
