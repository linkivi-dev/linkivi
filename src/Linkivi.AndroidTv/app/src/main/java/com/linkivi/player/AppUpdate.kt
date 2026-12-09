package com.linkivi.player

import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.pm.PackageInstaller
import android.os.Build
import org.json.JSONObject
import java.io.File
import java.net.HttpURLConnection
import java.net.URL

/**
 * The app's own update outside Google Play (players.md, rule 27 bis): once a day it asks Linkivi which APK it serves; a later
 * version is offered in the hidden settings, downloaded, then given to Android, which asks the person to confirm.
 */
class AppUpdate(private val context: Context, private val prefs: Prefs) {
    /** The later version Linkivi serves, or null. */
    @Volatile
    var available: String? = null
        private set

    /** « », « downloading:<percent> », « confirm », « permission » or « failed:<reason> ». */
    @Volatile
    var state: String = ""
        private set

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

    /** A minute after the start, then every day. */
    fun start() {
        if (fromPlay) return
        Thread({
            Thread.sleep(FIRST_CHECK_MS)
            while (true) {
                runCatching { check() }
                Thread.sleep(DAY_MS)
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

    /** « Installer »: Android first lets the person allow Linkivi to install apps, then confirms the install itself. */
    fun install() {
        if (available == null || state.startsWith("downloading")) return
        if (!context.packageManager.canRequestPackageInstalls()) {
            state = "permission"
            return
        }
        state = "downloading:0"
        Thread({
            state = runCatching { download().also(::give); "confirm" }.getOrElse { "failed:" + (it.message ?: it.javaClass.simpleName) }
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
                        if (total > 0) state = "downloading:" + (done * 100 / total)
                    }
                }
            }
        } finally {
            connection.disconnect()
        }
        return file
    }

    private fun give(file: File) {
        val installer = context.packageManager.packageInstaller
        val id = installer.createSession(PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL))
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

    private fun open(path: String): HttpURLConnection =
        (URL(prefs.server.trimEnd('/') + path).openConnection() as HttpURLConnection).apply {
            connectTimeout = 15_000
            readTimeout = 60_000
        }

    private companion object {
        const val PLAY = "com.android.vending"
        const val FIRST_CHECK_MS = 60_000L
        const val DAY_MS = 24 * 60 * 60 * 1000L
    }
}

/** Android's answer to the install: it first needs the person's confirmation, shown over the app. */
class UpdateReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) {
        if (intent.getIntExtra(PackageInstaller.EXTRA_STATUS, PackageInstaller.STATUS_FAILURE) != PackageInstaller.STATUS_PENDING_USER_ACTION) return
        @Suppress("DEPRECATION")
        val confirm = intent.getParcelableExtra<Intent>(Intent.EXTRA_INTENT) ?: return
        runCatching { context.startActivity(confirm.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) }
    }
}
