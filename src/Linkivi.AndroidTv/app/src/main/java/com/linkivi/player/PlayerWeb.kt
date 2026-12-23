package com.linkivi.player

import android.annotation.SuppressLint
import android.content.Context
import android.graphics.Bitmap
import android.graphics.Color
import android.net.Uri
import android.webkit.RenderProcessGoneDetail
import android.webkit.ServiceWorkerClient
import android.webkit.ServiceWorkerController
import android.webkit.WebChromeClient
import android.webkit.WebResourceError
import android.webkit.WebResourceRequest
import android.webkit.WebResourceResponse
import android.webkit.WebView
import android.webkit.WebViewClient
import java.io.ByteArrayInputStream
import java.io.FileInputStream

/** What the player's WebView tells the app. */
interface PlayerEvents {
    /** The page of the player could not be loaded, and no copy of it is kept (players.md, rule 24). */
    fun failed()

    fun loaded()

    /** The page starts, or starts again. */
    fun started()

    /** Android stopped the drawing of the page: the view is made again (rule 21). */
    fun gone()
}

/**
 * The WebView of the player (players.md, rules 20 to 23): full screen, sound without a gesture, only the server's pages, the
 * kept files answered from the disk before the network, ranges included.
 */
object PlayerWeb {
    @SuppressLint("SetJavaScriptEnabled")
    fun create(context: Context, prefs: Prefs, keeper: MediaKeeper, bridge: ShellBridge, events: PlayerEvents): WebView {
        val host = Uri.parse(prefs.server).host
        val web = WebView(context)
        // The videos played by Android show through it (rule 23 bis); the black comes from what is under.
        web.setBackgroundColor(Color.TRANSPARENT)
        web.isFocusable = true
        web.isFocusableInTouchMode = true
        with(web.settings) {
            javaScriptEnabled = true
            domStorageEnabled = true
            mediaPlaybackRequiresUserGesture = false
            userAgentString = "$userAgentString LinkiviAndroidTv/${BuildConfig.VERSION_NAME}"
        }
        web.addJavascriptInterface(bridge, "LinkiviNative")
        ServiceWorkerController.getInstance().setServiceWorkerClient(object : ServiceWorkerClient() {
            override fun shouldInterceptRequest(request: WebResourceRequest): WebResourceResponse? = kept(request, host, keeper)
        })
        web.webChromeClient = object : WebChromeClient() {
            /** Without it, a video shows Android's grey play button before its first picture. */
            override fun getDefaultVideoPoster(): Bitmap = Bitmap.createBitmap(1, 1, Bitmap.Config.ARGB_8888)
        }
        web.webViewClient = object : WebViewClient() {
            private var failed = false

            override fun shouldOverrideUrlLoading(view: WebView, request: WebResourceRequest): Boolean = request.url.host != host

            override fun shouldInterceptRequest(view: WebView, request: WebResourceRequest): WebResourceResponse? =
                kept(request, host, keeper)

            override fun onPageStarted(view: WebView, url: String?, favicon: Bitmap?) {
                failed = false
                events.started()
            }

            override fun onReceivedError(view: WebView, request: WebResourceRequest, error: WebResourceError) {
                if (request.isForMainFrame) fail()
            }

            override fun onReceivedHttpError(view: WebView, request: WebResourceRequest, errorResponse: WebResourceResponse) {
                if (request.isForMainFrame) fail()
            }

            override fun onPageFinished(view: WebView, url: String?) {
                if (!failed) events.loaded()
            }

            override fun onRenderProcessGone(view: WebView, detail: RenderProcessGoneDetail): Boolean {
                events.gone()
                return true
            }

            private fun fail() {
                failed = true
                events.failed()
            }
        }
        return web
    }

    /** A kept file, whole or by range (videos), from the app's disk; null for every other address. */
    private fun kept(request: WebResourceRequest, host: String?, keeper: MediaKeeper): WebResourceResponse? {
        if (request.url.host != host) return null
        val key = Kept.keyOfPath(request.url.path) ?: return null
        val (file, type) = keeper.open(key)
            ?: return WebResourceResponse("text/plain", "utf-8", 404, "Not Found", emptyMap(), ByteArrayInputStream(ByteArray(0)))
        val size = file.length()
        val header = request.requestHeaders.entries.firstOrNull { it.key.equals("Range", ignoreCase = true) }?.value
        val range = ByteRange.parse(header, size)
        val headers = mutableMapOf("Accept-Ranges" to "bytes", "Cache-Control" to "no-store")
        if (range == null) {
            headers["Content-Length"] = size.toString()
            return WebResourceResponse(type, null, 200, "OK", headers, FileInputStream(file))
        }
        headers["Content-Range"] = "bytes ${range.start}-${range.end}/$size"
        headers["Content-Length"] = range.length.toString()
        return WebResourceResponse(type, null, 206, "Partial Content", headers, RangeStream(file, range.start, range.length))
    }
}
