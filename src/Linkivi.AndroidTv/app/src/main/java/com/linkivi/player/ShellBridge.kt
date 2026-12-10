package com.linkivi.player

import android.webkit.JavascriptInterface
import org.json.JSONArray
import org.json.JSONObject

/**
 * `window.LinkiviNative`, the bridge between the web player and the app (ADR 0023). The player gives the files to keep and
 * what the hidden settings show; it reads its kept files from the disk.
 */
class ShellBridge(
    private val keeper: MediaKeeper,
    private val onReport: (JSONObject) -> Unit,
    private val onForget: () -> Unit,
    private val onProblem: (String) -> Unit,
) {
    @JavascriptInterface
    fun shell(): String = JSONObject().put("type", "androidtv").put("version", BuildConfig.VERSION_NAME).toString()

    @JavascriptInterface
    fun keep(token: String, urls: String) {
        val list = JSONArray(urls)
        keeper.keep(token, (0 until list.length()).map(list::getString))
    }

    @JavascriptInterface
    fun file(url: String): String = keeper.file(url)

    @JavascriptInterface
    fun share(url: String): Double = keeper.share(url)

    @JavascriptInterface
    fun report(json: String) {
        runCatching { onReport(JSONObject(json)) }
    }

    /** A file the device could not play: shown in the hidden settings (players.md, rule 23 bis). */
    @JavascriptInterface
    fun problem(text: String) = onProblem(text.take(200))

    @JavascriptInterface
    fun forget() {
        keeper.forget()
        onForget()
    }
}
