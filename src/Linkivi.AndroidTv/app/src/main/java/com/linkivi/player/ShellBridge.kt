package com.linkivi.player

import android.os.Build
import android.webkit.JavascriptInterface
import org.json.JSONArray
import org.json.JSONObject

/**
 * `window.LinkiviNative`, the bridge between the web player and the app (ADR 0023). The player gives the files to keep and
 * what the hidden settings show; it reads its kept files from the disk.
 */
class ShellBridge(
    private val keeper: MediaKeeper,
    private val videos: NativeVideos,
    private val onReport: (JSONObject) -> Unit,
    private val onForget: () -> Unit,
    private val onRestart: () -> Unit,
    private val picture: WindowPicture,
    private val update: AppUpdate,
    private val pages: PageWatch,
) {
    @JavascriptInterface
    fun shell(): String = JSONObject()
        .put("type", "androidtv")
        .put("version", BuildConfig.VERSION_NAME)
        .put("system", "Android ${Build.VERSION.RELEASE}")
        .put("update", update.mode())
        .toString()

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

    @JavascriptInterface
    fun videoOpen(id: Int, source: String) = videos.open(id, source)

    @JavascriptInterface
    fun videoPlay(id: Int) = videos.play(id)

    @JavascriptInterface
    fun videoPause(id: Int) = videos.pause(id)

    @JavascriptInterface
    fun videoSeek(id: Int, seconds: Double) = videos.seek(id, seconds)

    @JavascriptInterface
    fun videoVolume(id: Int, volume: Double) = videos.volume(id, volume)

    @JavascriptInterface
    fun videoPlace(id: Int, place: String) = videos.place(id, place)

    @JavascriptInterface
    fun videoClose(id: Int) = videos.close(id)

    @JavascriptInterface
    fun videoState(id: Int): String = videos.state(id)

    @JavascriptInterface
    fun videoFrame(source: String, seconds: Double): String = videos.frame(source, seconds)

    @JavascriptInterface
    fun restart() = onRestart()

    @JavascriptInterface
    fun refetch() = keeper.refetch()

    @JavascriptInterface
    fun refetched(): Double = keeper.refetched()

    @JavascriptInterface
    fun capture(side: Int) = picture.take(side)

    @JavascriptInterface
    fun captured(): String = picture.taken()

    @JavascriptInterface
    fun update() = update.installFromLinkivi()

    @JavascriptInterface
    fun updated(): String = update.told()

    @JavascriptInterface
    fun watch(page: String) = pages.watch(page)

    @JavascriptInterface
    fun frozen(): String = pages.frozen()

    @JavascriptInterface
    fun forget() {
        keeper.forget()
        onForget()
    }
}
