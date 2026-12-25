package com.linkivi.player

import android.os.Build
import android.os.Handler
import android.os.Looper
import android.webkit.WebView

/**
 * A page written by a customer runs in the same process as the player: an endless loop in it stops everything (players.md, rule 21).
 * While such a page runs, the app asks the player for a sign of life; without an answer it stops that process, and the player starts again.
 */
class PageWatch(private val web: () -> WebView?) {
    private val main = Handler(Looper.getMainLooper())
    private val silence = PageSilence(UNANSWERED)
    private val ask = Runnable(::askPlayer)

    fun watch(page: String) {
        silence.watch(page)
        main.removeCallbacks(ask)
        if (page.isNotEmpty()) main.postDelayed(ask, EVERY_MS)
    }

    /** The page that froze the player before this start, or ""; told once. */
    fun frozen(): String = silence.takeFrozen()

    fun stop() = main.removeCallbacks(ask)

    private fun askPlayer() {
        val player = web() ?: return
        if (!silence.mayAsk()) {
            silence.freeze()
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) player.webViewRenderProcess?.terminate()
            return
        }
        player.evaluateJavascript("1") { silence.answered() }
        main.postDelayed(ask, EVERY_MS)
    }

    private companion object {
        const val EVERY_MS = 3_000L
        const val UNANSWERED = 7
    }
}

/**
 * How many questions in a row the player has left without an answer while a page runs. Questions and not seconds: a device that slept
 * for an hour asked nothing, and its page is not to blame. Called from the bridge and from the main thread.
 */
class PageSilence(private val limit: Int) {
    private var page = ""
    private var unanswered = 0
    private var frozen = ""

    @Synchronized
    fun watch(page: String) {
        this.page = page
        unanswered = 0
    }

    @Synchronized
    fun answered() {
        unanswered = 0
    }

    /** False once enough questions are left without an answer; counts the one about to be asked. */
    @Synchronized
    fun mayAsk(): Boolean = page.isEmpty() || unanswered++ < limit

    @Synchronized
    fun freeze() {
        frozen = page
        page = ""
    }

    @Synchronized
    fun takeFrozen(): String = frozen.also { frozen = "" }
}
