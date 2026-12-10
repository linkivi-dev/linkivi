package com.linkivi.player

import android.content.Context
import android.hardware.display.DisplayManager
import android.media.MediaCodecList
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import android.os.Build
import android.provider.Settings
import android.view.Display
import android.webkit.WebView
import java.net.Inet4Address

/** What the hidden settings and the error page say about the device (players.md, rules 24 and 26). */
class DeviceInfo(private val context: Context) {
    /** « wifi », « ethernet » or « none ». */
    fun network(): String {
        val connectivity = context.getSystemService(ConnectivityManager::class.java) ?: return "none"
        val capabilities = connectivity.getNetworkCapabilities(connectivity.activeNetwork) ?: return "none"
        return when {
            capabilities.hasTransport(NetworkCapabilities.TRANSPORT_ETHERNET) -> "ethernet"
            capabilities.hasTransport(NetworkCapabilities.TRANSPORT_WIFI) -> "wifi"
            else -> "other"
        }
    }

    fun ipAddress(): String? {
        val connectivity = context.getSystemService(ConnectivityManager::class.java) ?: return null
        val links = connectivity.getLinkProperties(connectivity.activeNetwork) ?: return null
        return links.linkAddresses.map { it.address }.firstOrNull { it is Inet4Address }?.hostAddress
    }

    fun model(): String {
        val maker = Build.MANUFACTURER.replaceFirstChar(Char::uppercaseChar)
        return if (Build.MODEL.startsWith(Build.MANUFACTURER, ignoreCase = true)) Build.MODEL else "$maker ${Build.MODEL}"
    }

    fun android(): String = Build.VERSION.RELEASE

    /** The size of the picture the device sends, in pixels. */
    fun size(): String {
        val mode = context.getSystemService(DisplayManager::class.java)?.getDisplay(Display.DEFAULT_DISPLAY)?.mode
        return if (mode == null) "" else "${mode.physicalWidth} × ${mode.physicalHeight}"
    }

    /** The H.264 decoder the WebView can use, hardware first, with the largest picture it reads: « c2.mtk.avc.decoder · 4096 × 2176 ». */
    fun videoDecoder(): String {
        val decoders = MediaCodecList(MediaCodecList.REGULAR_CODECS).codecInfos
            .filter { !it.isEncoder && it.supportedTypes.any { type -> type.equals(AVC, ignoreCase = true) } }
        val best = decoders.firstOrNull { Build.VERSION.SDK_INT < Build.VERSION_CODES.Q || it.isHardwareAccelerated } ?: decoders.firstOrNull()
            ?: return "—"
        val video = runCatching { best.getCapabilitiesForType(AVC).videoCapabilities }.getOrNull() ?: return best.name
        return "${best.name} · ${video.supportedWidths.upper} × ${video.supportedHeights.upper}"
    }

    fun webView(): String? = WebView.getCurrentWebViewPackage()?.versionName

    /** Android 10 and later start the app at power-on only with « display over other apps » (players.md, rule 21). */
    fun canAutostart(): Boolean = Settings.canDrawOverlays(context)

    fun freeBytes(): Long = context.filesDir.usableSpace

    private companion object {
        const val AVC = "video/avc"
    }
}
