package com.linkivi.player

import android.os.Build
import android.os.Handler
import android.os.Looper
import android.os.SystemClock
import android.webkit.WebView

/**
 * A page written by a customer runs in the same process as the player: an endless loop in it stops everything (players.md, rule 21).
 * While such a page runs, the app asks the player for a sign of life; without an answer it stops that process, and the player starts again.
 */
class PageWatch(private val web: () -> WebView?) {
    private val main = Handler(Looper.getMainLooper())
    private val silence = PageSilence(LIMIT_MS)
    private val ask = Runnable(::askPlayer)

    fun watch(page: String) {
        silence.watch(page, SystemClock.elapsedRealtime())
        main.removeCallbacks(ask)
        if (page.isNotEmpty()) main.postDelayed(ask, EVERY_MS)
    }

    /** The page that froze the player before this start, or ""; told once. */
    fun frozen(): String = silence.takeFrozen()

    fun stop() = main.removeCallbacks(ask)

    private fun askPlayer() {
        val player = web() ?: return
        if (silence.isTooLong(SystemClock.elapsedRealtime())) {
            silence.freeze()
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) player.webViewRenderProcess?.terminate()
            return
        }
        player.evaluateJavascript("1") { silence.answered(SystemClock.elapsedRealtime()) }
        main.postDelayed(ask, EVERY_MS)
    }

    private companion object {
        const val EVERY_MS = 3_000L
        const val LIMIT_MS = 20_000L
    }
}

/** Since when the player has not answered while a page runs. Called from the bridge and from the main thread. */
class PageSilence(private val limitMs: Long) {
    private var page = ""
    private var last = 0L
    private var frozen = ""

    @Synchronized
    fun watch(page: String, now: Long) {
        this.page = page
        last = now
    }

    @Synchronized
    fun answered(now: Long) {
        last = now
    }

    @Synchronized
    fun isTooLong(now: Long): Boolean = page.isNotEmpty() && now - last >= limitMs

    @Synchronized
    fun freeze() {
        frozen = page
        page = ""
    }

    @Synchronized
    fun takeFrozen(): String = frozen.also { frozen = "" }
}
