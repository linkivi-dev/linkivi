package com.linkivi.player

import android.annotation.SuppressLint
import android.app.Activity
import android.app.ActivityManager
import android.app.AlarmManager
import android.app.PendingIntent
import android.app.admin.DevicePolicyManager
import android.content.Intent
import android.graphics.Color
import android.net.Uri
import android.os.Build
import android.os.Bundle
import android.os.SystemClock
import android.provider.Settings
import android.view.KeyEvent
import android.view.MotionEvent
import android.view.View
import android.view.WindowInsets
import android.view.WindowInsetsController
import android.view.WindowManager
import android.webkit.WebStorage
import android.webkit.WebView
import android.widget.FrameLayout
import android.window.OnBackInvokedDispatcher
import org.json.JSONObject
import java.io.File

/**
 * The Android TV shell (players.md, rules 20 to 26; ADR 0023): the web player full screen, and above it, when needed, the
 * app's own pages: the network error and the hidden settings.
 */
class MainActivity : Activity(), PlayerEvents, AppActions {
    private lateinit var prefs: Prefs
    private lateinit var keeper: MediaKeeper
    private lateinit var videos: NativeVideos
    private lateinit var update: AppUpdate
    private lateinit var root: FrameLayout
    private lateinit var overlay: WebView
    private var player: WebView? = null
    private val pages = PageWatch { player }
    private val taps = TapCounter()
    private val guard = PinGuard(SystemClock::elapsedRealtime)

    @Volatile
    private var report: JSONObject? = null

    /** « error », « webview » or « settings »; null when only the player shows. */
    private var page: String? = null
    private var failed = false

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        restartAfterCrash()
        prefs = Prefs(this)
        keeper = MediaKeeper(File(filesDir, "kept"), prefs.server)
        videos = NativeVideos(this, keeper)
        update = AppUpdate.of(this).also(AppUpdate::start)
        update.onQuestion = { runOnUiThread { if (isInLockTaskMode()) stopLockTask() } }
        window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON)
        root = FrameLayout(this).apply { setBackgroundColor(NIGHT) }
        setContentView(root)
        root.addView(videos.view, matchParent())
        overlay = newOverlay()
        val version = webViewMajor(DeviceInfo(this).webView())
        if (version != null && version < WEBVIEW_MIN) {
            show("webview")
        } else {
            startPlayer()
        }
        askAutostartOnce()
        // Android 13 and later send the back gesture of a phone here, not as a key: it closes the settings, and does nothing else (rule 22).
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            onBackInvokedDispatcher.registerOnBackInvokedCallback(OnBackInvokedDispatcher.PRIORITY_DEFAULT) {
                if (page == "settings") close()
            }
        }
    }

    override fun onResume() {
        super.onResume()
        hideSystemBars()
        lockWhenManaged()
    }

    override fun onWindowFocusChanged(hasFocus: Boolean) {
        super.onWindowFocusChanged(hasFocus)
        if (hasFocus) hideSystemBars()
    }

    override fun onDestroy() {
        pages.stop()
        videos.closeAll()
        keeper.close()
        player?.destroy()
        overlay.destroy()
        super.onDestroy()
    }

    /** On a touch screen (phone, tablet), five taps within 3 seconds open the hidden settings too (rule 25). */
    override fun dispatchTouchEvent(event: MotionEvent): Boolean {
        if (page == null && event.actionMasked == MotionEvent.ACTION_DOWN && taps.tap(event.eventTime)) {
            show("settings")
            return true
        }
        return super.dispatchTouchEvent(event)
    }

    /** Back does nothing (kiosk, rule 22); five OK or a long Menu open the hidden settings (rule 25). */
    override fun dispatchKeyEvent(event: KeyEvent): Boolean {
        if (page == "settings") {
            if (event.keyCode == KeyEvent.KEYCODE_BACK) {
                if (event.action == KeyEvent.ACTION_UP) close()
                return true
            }
            return super.dispatchKeyEvent(event)
        }
        when (event.keyCode) {
            KeyEvent.KEYCODE_BACK -> return true
            KeyEvent.KEYCODE_DPAD_CENTER, KeyEvent.KEYCODE_ENTER, KeyEvent.KEYCODE_NUMPAD_ENTER ->
                if (event.action == KeyEvent.ACTION_DOWN && event.repeatCount == 0 && taps.tap(event.eventTime)) {
                    show("settings")
                    return true
                }
            KeyEvent.KEYCODE_MENU ->
                if (event.action == KeyEvent.ACTION_DOWN && event.eventTime - event.downTime >= LONG_PRESS_MS) {
                    show("settings")
                    return true
                }
        }
        return super.dispatchKeyEvent(event)
    }

    override fun failed() {
        failed = true
        if (page == null) show("error")
    }

    override fun loaded() {
        failed = false
        if (page == "error") close()
    }

    override fun started() = videos.closeAll()

    override fun gone() = runOnUiThread {
        videos.closeAll()
        player?.let {
            root.removeView(it)
            it.destroy()
        }
        player = null
        startPlayer()
    }

    override fun act(name: String) = runOnUiThread {
        when (name) {
            "retry" -> player?.loadUrl(prefs.playerUrl)
            "reload" -> {
                close()
                player?.reload()
            }
            "network" -> open(Settings.ACTION_WIFI_SETTINGS)
            "autostart" -> open(Settings.ACTION_MANAGE_OVERLAY_PERMISSION, Uri.parse("package:$packageName"))
            "quit" -> {
                if (isInLockTaskMode()) stopLockTask()
                open(Settings.ACTION_SETTINGS)
                finish()
            }
            "check-update" -> Thread { runCatching { update.check() } }.start()
            "update" -> {
                if (!packageManager.canRequestPackageInstalls()) {
                    open(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:$packageName"))
                }
                update.install()
            }
            "disconnect" -> {
                close()
                disconnect()
            }
            "close" -> close()
        }
    }

    override fun changeServer(url: String) = runOnUiThread {
        disconnect()
        prefs.server = url
        recreate()
    }

    private fun startPlayer() {
        val bridge = ShellBridge(
            keeper,
            videos,
            onReport = { report = it.also(::keepCode) },
            onForget = { prefs.settingsCode = null },
            // The whole app page, videos included, starts again; the kept files stay (rule 44).
            onRestart = { runOnUiThread(::recreate) },
            picture = WindowPicture(this),
            update = update,
            pages = pages,
        )
        val web = PlayerWeb.create(this, prefs, keeper, bridge, this)
        // Above the videos, under the app's own pages.
        root.addView(web, 1, matchParent())
        player = web
        web.loadUrl(prefs.playerUrl)
        web.requestFocus()
    }

    private fun keepCode(shown: JSONObject) {
        if (!shown.isNull("settingsCode")) prefs.settingsCode = shown.getString("settingsCode")
    }

    /** Token, kept files and the player's storage go: the player shows a new code (rule 26, « Déconnecter cet écran »). */
    private fun disconnect() {
        keeper.forget()
        prefs.settingsCode = null
        report = null
        WebStorage.getInstance().deleteAllData()
        player?.evaluateJavascript("try { localStorage.clear() } catch (e) {}") {
            player?.clearCache(true)
            player?.loadUrl(prefs.playerUrl)
        }
    }

    @SuppressLint("SetJavaScriptEnabled")
    private fun newOverlay(): WebView {
        val web = WebView(this)
        web.setBackgroundColor(NIGHT)
        web.settings.javaScriptEnabled = true
        web.isFocusable = true
        web.visibility = View.GONE
        web.addJavascriptInterface(
            AppBridge(this, prefs, keeper, update, DeviceInfo(this), guard, { report }, this),
            "LinkiviApp",
        )
        root.addView(web, matchParent())
        return web
    }

    private fun matchParent() = FrameLayout.LayoutParams(FrameLayout.LayoutParams.MATCH_PARENT, FrameLayout.LayoutParams.MATCH_PARENT)

    private fun show(name: String) {
        page = name
        val file = if (name == "settings") "settings.html" else "error.html#$name"
        overlay.loadUrl("file:///android_asset/$file")
        overlay.visibility = View.VISIBLE
        overlay.requestFocus()
    }

    private fun close() {
        if (page == "webview") return
        page = null
        if (failed) {
            show("error")
            return
        }
        overlay.visibility = View.GONE
        overlay.loadUrl("about:blank")
        player?.requestFocus()
    }

    private fun open(action: String, data: Uri? = null) {
        val intent = Intent(action).apply { if (data != null) setData(data) }
        runCatching { startActivity(intent) }.onFailure { runCatching { startActivity(Intent(Settings.ACTION_SETTINGS)) } }
    }

    /** Asked once, at the first start: without it, Android 10 and later do not start the app at power-on (rule 21). */
    private fun askAutostartOnce() {
        if (prefs.askedAutostart || Settings.canDrawOverlays(this)) return
        prefs.askedAutostart = true
        open(Settings.ACTION_MANAGE_OVERLAY_PERMISSION, Uri.parse("package:$packageName"))
    }

    private fun hideSystemBars() {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.R) return hideSystemBarsLegacy()
        window.insetsController?.let {
            it.hide(WindowInsets.Type.systemBars())
            it.systemBarsBehavior = WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE
        }
    }

    @Suppress("DEPRECATION")
    private fun hideSystemBarsLegacy() {
        window.decorView.systemUiVisibility = View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY or View.SYSTEM_UI_FLAG_FULLSCREEN or
            View.SYSTEM_UI_FLAG_HIDE_NAVIGATION or View.SYSTEM_UI_FLAG_LAYOUT_STABLE or
            View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN or View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION
    }

    /** On a managed device only, the app locks itself in front; it never asks for it (rule 22). */
    private fun lockWhenManaged() {
        val policy = getSystemService(DevicePolicyManager::class.java) ?: return
        if (policy.isLockTaskPermitted(packageName) && !isInLockTaskMode()) runCatching { startLockTask() }
    }

    private fun isInLockTaskMode(): Boolean =
        getSystemService(ActivityManager::class.java)?.lockTaskModeState != ActivityManager.LOCK_TASK_MODE_NONE

    /** After a crash, the app starts again two seconds later (rule 21). */
    private fun restartAfterCrash() {
        val previous = Thread.getDefaultUncaughtExceptionHandler()
        Thread.setDefaultUncaughtExceptionHandler { thread, error ->
            runCatching {
                val intent = Intent(this, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)
                val pending = PendingIntent.getActivity(this, 0, intent, PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_CANCEL_CURRENT)
                getSystemService(AlarmManager::class.java)?.set(AlarmManager.RTC, System.currentTimeMillis() + 2_000, pending)
            }
            previous?.uncaughtException(thread, error)
        }
    }

    private companion object {
        val NIGHT = Color.rgb(0x0B, 0x1F, 0x3A)
        const val LONG_PRESS_MS = 800L
    }
}
