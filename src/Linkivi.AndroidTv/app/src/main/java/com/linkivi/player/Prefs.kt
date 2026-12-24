package com.linkivi.player

import android.content.Context

/** What the app keeps between starts: the server, the last settings code received, whether it asked for autostart. */
class Prefs(context: Context) {
    private val store = context.getSharedPreferences("linkivi", Context.MODE_PRIVATE)

    var server: String
        get() = store.getString("server", null) ?: BuildConfig.SERVER_URL
        set(value) = store.edit().putString("server", value).apply()

    /** The code of the hidden settings (players.md, rule 25); null before the screen is connected. */
    var settingsCode: String?
        get() = store.getString("settingsCode", null)
        set(value) = store.edit().putString("settingsCode", value).apply()

    var askedAutostart: Boolean
        get() = store.getBoolean("askedAutostart", false)
        set(value) = store.edit().putBoolean("askedAutostart", value).apply()

    /** The version being installed without a question; if the app comes back in it, updates at night are allowed (players.md, rule 50). */
    var silentVersion: String?
        get() = store.getString("silentVersion", null)
        set(value) = store.edit().putString("silentVersion", value).commit().let { }

    /** This device already updated the app by itself, without asking anyone. */
    var silentWorks: Boolean
        get() = store.getBoolean("silentWorks", false)
        set(value) = store.edit().putBoolean("silentWorks", value).apply()

    val playerUrl: String get() = server.trimEnd('/') + "/player"

    companion object {
        /** An https address, or http on the development addresses (the service worker needs https, players.md rule 10). */
        fun isServer(url: String): Boolean {
            val parsed = runCatching { java.net.URI(url.trim()) }.getOrNull() ?: return false
            val host = parsed.host ?: return false
            return parsed.scheme == "https" || (parsed.scheme == "http" && host in setOf("localhost", "10.0.2.2"))
        }
    }
}
