package com.linkivi.player

import android.content.Context
import android.text.format.Formatter
import android.webkit.JavascriptInterface
import org.json.JSONObject

/** What the app's own pages can do: the error page and the hidden settings (players.md, rules 24 to 26). */
interface AppActions {
    /** « retry », « reload », « network », « autostart », « check-update », « update », « quit », « disconnect » or « close ». */
    fun act(name: String)

    fun changeServer(url: String)
}

/** `window.LinkiviApp` in the app's own pages (assets/settings.html, assets/error.html). */
class AppBridge(
    private val context: Context,
    private val prefs: Prefs,
    private val keeper: MediaKeeper,
    private val update: AppUpdate,
    private val device: DeviceInfo,
    private val guard: PinGuard,
    private val report: () -> JSONObject?,
    private val videoProblem: () -> String?,
    private val actions: AppActions,
) {
    /** Every text of the pages, in the device's language (ADR 0003). */
    @JavascriptInterface
    fun texts(): String {
        val texts = JSONObject()
        for (field in R.string::class.java.fields) {
            texts.put(field.name, context.getString(field.getInt(null)))
        }
        return texts.toString()
    }

    @JavascriptInterface
    fun info(): String {
        val shown = report()
        val stats = keeper.stats()
        return JSONObject()
            .put("screen", shown?.optString("name").orEmpty())
            .put("online", shown?.optBoolean("online", false) ?: false)
            .put("revision", shown?.optString("revision").orEmpty().take(8))
            .put("network", device.network())
            .put("ip", device.ipAddress().orEmpty())
            .put("images", stats.images)
            .put("videos", stats.videos)
            .put("used", Formatter.formatShortFileSize(context, stats.bytes))
            .put("free", Formatter.formatShortFileSize(context, device.freeBytes()))
            .put("lastError", keeper.lastError.orEmpty())
            .put("videoProblem", videoProblem().orEmpty())
            .put("decoder", device.videoDecoder())
            .put("model", device.model())
            .put("android", device.android())
            .put("size", device.size())
            .put("app", BuildConfig.VERSION_NAME)
            .put("player", shown?.optString("player").orEmpty())
            .put("webView", device.webView().orEmpty())
            .put("autostart", device.canAutostart())
            .put("server", prefs.server)
            .put("needsCode", !prefs.settingsCode.isNullOrEmpty())
            .toString()
    }

    /** The later version offered (players.md, rule 27 bis) and where its install is: see [AppUpdate.state]. */
    @JavascriptInterface
    fun update(): String = JSONObject()
        .put("available", update.available.orEmpty())
        .put("state", update.state)
        .toString()

    /** « ok », « wrong:<tries left> » or « locked:<seconds> » (players.md, rule 25). */
    @JavascriptInterface
    fun code(typed: String): String = guard.check(typed, prefs.settingsCode)

    @JavascriptInterface
    fun act(name: String) = actions.act(name)

    /** « ok », or « invalid » for an address that is not https. */
    @JavascriptInterface
    fun server(url: String): String {
        if (!Prefs.isServer(url)) return "invalid"
        actions.changeServer(url.trim().trimEnd('/'))
        return "ok"
    }
}
