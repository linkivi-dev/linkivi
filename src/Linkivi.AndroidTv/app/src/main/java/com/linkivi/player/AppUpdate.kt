package com.linkivi.player

import android.annotation.SuppressLint
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.pm.PackageInstaller
import android.os.Build
import android.provider.Settings
import org.json.JSONObject
import java.io.File
import java.net.HttpURLConnection
import java.net.URL
import java.util.Calendar

/**
 * The app's own update outside Google Play (players.md, rules 27 bis, 49 and 50; ADR 0052): it asks Linkivi which APK it serves; a later
 * version is installed from the hidden settings, on request from Linkivi, or at night. Android 12 and later need no answer from anyone once the
 * app may install apps; before, Android asks its question on the device. One per process: the page that asked may start again meanwhile.
 */
class AppUpdate private constructor(private val context: Context) {
    private val prefs = Prefs(context)
    private var started = false

    /** The later version Linkivi serves, or null. */
    @Volatile
    var available: String? = null
        private set

    /** « », « downloading:<percent> », « installing », « confirm », « permission » or « failed:<reason> », for the hidden settings. */
    @Volatile
    var state: String = ""
        private set

    /** What failed, in a word for Linkivi: « download », « install » or « refused ». */
    @Volatile
    private var failure = "install"

    /** An update at night never shows a question: nobody is there, and it would hide the contents. */
    @Volatile
    private var atNight = false

    /** Called before Android shows its question: a locked app must leave its place to it. */
    @Volatile
    var onQuestion: () -> Unit = {}

    /** Installed by Google Play, the app is updated by Play and never offers its own update. */
    val fromPlay: Boolean
        get() = runCatching {
            val installer = if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.R) {
                context.packageManager.getInstallSourceInfo(context.packageName).installingPackageName
            } else {
                @Suppress("DEPRECATION")
                context.packageManager.getInstallerPackageName(context.packageName)
            }
            installer == PLAY
        }.getOrDefault(false)

    /**
     * What Linkivi can ask of this device (rule 48): « store », « setup » (a permission is missing), « confirm » (Android 9 to 11) or « auto ».
     * Without « display over other apps », the app would not come back by itself after its update.
     */
    fun mode(): String = when {
        fromPlay -> "store"
        !context.packageManager.canRequestPackageInstalls() -> "setup"
        Build.VERSION.SDK_INT < Build.VERSION_CODES.S -> "confirm"
        !Settings.canDrawOverlays(context) -> "setup"
        else -> "auto"
    }

    /** Where the update asked by Linkivi stands (rule 49): « downloading:<percent> », « installing », « confirm » or « failed:<why> ». */
    fun told(): String = when {
        state.startsWith("failed") -> "failed:$failure"
        state == "permission" -> "failed:unsupported"
        else -> state
    }

    /** A minute after the start, then every night. */
    @Synchronized
    fun start() {
        if (started || fromPlay) return
        started = true
        // The app came back in the version it installed without a question: it can do it again at night.
        prefs.silentVersion?.let {
            if (it == BuildConfig.VERSION_NAME) prefs.silentWorks = true
            prefs.silentVersion = null
        }
        Thread({
            Thread.sleep(FIRST_CHECK_MS)
            runCatching { check() }
            while (true) {
                Thread.sleep(NightTime.until(Calendar.getInstance(), (0..59).random()))
                runCatching { check() }
                if (prefs.silentWorks && mode() == "auto") begin(night = true)
            }
        }, "linkivi-update").apply { isDaemon = true }.start()
    }

    fun check() {
        val connection = open("/android/version")
        try {
            if (connection.responseCode != HttpURLConnection.HTTP_OK) return
            val version = JSONObject(connection.inputStream.bufferedReader().readText()).optString("version")
            available = version.takeIf { AppVersion.isNewer(it, BuildConfig.VERSION_NAME) }
        } finally {
            connection.disconnect()
        }
    }

    /** « Installer »: Android first lets the person allow Linkivi to install apps. */
    fun install() {
        if (available != null) begin(night = false)
    }

    /** Asked from Linkivi: the version served now, even if the app did not know it yet. */
    fun installFromLinkivi() = begin(night = false, look = true)

    @Synchronized
    private fun begin(night: Boolean, look: Boolean = false) {
        // Asked while the night's update downloads: someone waits for it, Android may ask its question.
        if (!night) atNight = false
        if (state.startsWith("downloading") || state == "installing" || (!look && available == null)) return
        if (!context.packageManager.canRequestPackageInstalls()) {
            state = "permission"
            return
        }
        atNight = night
        state = "downloading:0"
        Thread({
            try {
                failure = "download"
                if (look) check()
                checkNotNull(available) { "version" }
                val file = download()
                failure = "install"
                state = "installing"
                give(file)
            } catch (error: Exception) {
                state = "failed:" + (error.message ?: error.javaClass.simpleName)
            }
        }, "linkivi-update-download").apply { isDaemon = true }.start()
    }

    private fun download(): File {
        val file = File(context.cacheDir, "update.apk")
        val connection = open("/android")
        try {
            check(connection.responseCode == HttpURLConnection.HTTP_OK) { "HTTP ${connection.responseCode}" }
            val total = connection.contentLengthLong
            var done = 0L
            connection.inputStream.use { input ->
                file.outputStream().use { output ->
                    val buffer = ByteArray(64 * 1024)
                    while (true) {
                        val read = input.read(buffer)
                        if (read < 0) break
                        output.write(buffer, 0, read)
                        done += read
                        if (total > 0) state = "downloading:${done * 100 / total}"
                    }
                }
            }
            check(total <= 0 || done == total) { "$done / $total" }
        } finally {
            connection.disconnect()
        }
        return file
    }

    @SuppressLint("RequestInstallPackagesPolicy")
    private fun give(file: File) {
        val installer = context.packageManager.packageInstaller
        val params = PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
            params.setRequireUserAction(PackageInstaller.SessionParams.USER_ACTION_NOT_REQUIRED)
            prefs.silentVersion = available
        }
        val id = installer.createSession(params)
        installer.openSession(id).use { session ->
            file.inputStream().use { input ->
                session.openWrite("linkivi.apk", 0, file.length()).use { output ->
                    input.copyTo(output)
                    session.fsync(output)
                }
            }
            val flags = PendingIntent.FLAG_UPDATE_CURRENT or
                if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) PendingIntent.FLAG_MUTABLE else 0
            val done = PendingIntent.getBroadcast(context, id, Intent(context, UpdateReceiver::class.java), flags)
            session.commit(done.intentSender)
        }
        file.delete()
    }

    /** Android's answer to the install; after a success, this app is already replaced. */
    fun answered(intent: Intent) {
        when (val status = intent.getIntExtra(PackageInstaller.EXTRA_STATUS, PackageInstaller.STATUS_FAILURE)) {
            PackageInstaller.STATUS_PENDING_USER_ACTION -> ask(intent)
            PackageInstaller.STATUS_SUCCESS -> Unit
            else -> {
                prefs.silentVersion = null
                failure = if (status == PackageInstaller.STATUS_FAILURE_ABORTED) "refused" else "install"
                state = "failed:" + (intent.getStringExtra(PackageInstaller.EXTRA_STATUS_MESSAGE) ?: status.toString())
            }
        }
    }

    /** Android wants a confirmation, shown over the app; at night it is given up, and not tried again until an update works without it. */
    private fun ask(intent: Intent) {
        prefs.silentVersion = null
        prefs.silentWorks = false
        if (atNight) {
            state = ""
            runCatching {
                context.packageManager.packageInstaller.abandonSession(intent.getIntExtra(PackageInstaller.EXTRA_SESSION_ID, -1))
            }
            return
        }
        @Suppress("DEPRECATION")
        val confirm = intent.getParcelableExtra<Intent>(Intent.EXTRA_INTENT) ?: return
        state = "confirm"
        onQuestion()
        runCatching { context.startActivity(confirm.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) }
    }

    private fun open(path: String): HttpURLConnection =
        (URL(prefs.server.trimEnd('/') + path).openConnection() as HttpURLConnection).apply {
            connectTimeout = 15_000
            readTimeout = 60_000
        }

    companion object {
        private const val PLAY = "com.android.vending"
        private const val FIRST_CHECK_MS = 60_000L

        // The application's own context: it lives as long as the process.
        @SuppressLint("StaticFieldLeak")
        @Volatile
        private var only: AppUpdate? = null

        fun of(context: Context): AppUpdate = only ?: synchronized(this) {
            only ?: AppUpdate(context.applicationContext).also { only = it }
        }
    }
}

class UpdateReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) = AppUpdate.of(context).answered(intent)
}
