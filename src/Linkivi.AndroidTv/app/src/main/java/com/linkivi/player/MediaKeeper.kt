package com.linkivi.player

import java.io.File
import java.io.FileOutputStream
import java.io.IOException
import java.net.HttpURLConnection
import java.net.URL

/**
 * Keeps the images and videos of the received version on the app's disk (players.md, rule 23; ADR 0023): one download at a
 * time, the first in line first, a cut download resumed, a failed one tried again after 30 seconds, the files no longer
 * wanted deleted. The WebView reads a kept file from the disk, online or not.
 */
class MediaKeeper(
    private val dir: File,
    private val server: String,
    private val now: () -> Long = System::currentTimeMillis,
    private val retryMs: Long = 30_000,
    private val silenceMs: Int = 90_000,
) {
    data class Stats(val images: Int, val videos: Int, val bytes: Long)

    private val lock = Object()
    private var token: String? = null
    private var wanted: List<String> = emptyList()
    private val front = ArrayDeque<String>()
    private val urls = HashMap<String, String>()
    private val shares = HashMap<String, Double>()
    private val failedAt = HashMap<String, Long>()

    /** Kept files to download again, the old one staying until the new one is complete (rule 46). */
    private val again = LinkedHashSet<String>()
    private var againCount = 0

    @Volatile
    private var closed = false
    private var worker: Thread? = null

    /** The last failure, for the hidden settings: « HTTP 404 », « No space left »… */
    @Volatile
    var lastError: String? = null
        private set

    init {
        dir.mkdirs()
    }

    /** Every file of the version, in the order they are played; the others are deleted. */
    fun keep(token: String, list: List<String>) {
        synchronized(lock) {
            this.token = token
            val absolute = list.map(::absolute)
            wanted = absolute.map(Kept::keyOf)
            absolute.forEach { urls[Kept.keyOf(it)] = it }
            Kept.stale(storedKeys(), wanted + front).forEach(::delete)
            again.retainAll(wanted.toSet())
            lock.notifyAll()
        }
        start()
    }

    /** The local address of a kept file, or "" while it is not: it then goes first in line. */
    fun file(url: String): String {
        val absolute = absolute(url)
        val key = Kept.keyOf(absolute)
        if (fileOf(key).exists()) return Kept.localPath(key)
        synchronized(lock) {
            urls[key] = absolute
            if (failedAt[key]?.let { now() - it >= retryMs } == true) failedAt.remove(key)
            if (key !in front) front.addFirst(key)
            lock.notifyAll()
        }
        start()
        return ""
    }

    /** The share downloaded, from 0 to 1, or -1 when the last try failed less than 30 seconds ago. */
    fun share(url: String): Double {
        val key = Kept.keyOf(absolute(url))
        synchronized(lock) {
            failedAt[key]?.let { if (now() - it < retryMs) return -1.0 }
            return shares[key] ?: 0.0
        }
    }

    /** « Forcer publier » (rule 46): every kept file of the version is downloaded again. */
    fun refetch() {
        synchronized(lock) {
            val kept = wanted.filter { fileOf(it).exists() }
            failedAt.clear()
            // What an interrupted download left is not continued: the whole file comes again. Unless one is being written right now.
            if (again.isEmpty()) kept.forEach { File(dir, "$it.part").delete() }
            again.clear()
            again += kept
            againCount = again.size
            lock.notifyAll()
        }
        start()
    }

    /** The share of [refetch] done, from 0 to 1. */
    fun refetched(): Double {
        synchronized(lock) {
            if (again.isEmpty()) return 1.0
            val current = shares[again.first()] ?: 0.0
            return (againCount - again.size + current.coerceAtMost(0.99)) / againCount
        }
    }

    /** The app starts again: this keeper stops, another one takes over the same files. */
    fun close() {
        synchronized(lock) {
            closed = true
            lock.notifyAll()
        }
    }

    /** The kept file of a local address, with its type; null when it is not kept. */
    fun open(key: String): Pair<File, String>? {
        val file = fileOf(key)
        if (!file.exists()) return null
        val type = File(dir, "$key.type").takeIf(File::exists)?.readText()?.trim()
        return file to (type?.takeIf(String::isNotEmpty) ?: "application/octet-stream")
    }

    fun stats(): Stats {
        var images = 0
        var videos = 0
        var bytes = 0L
        for (key in keptKeys()) {
            val (file, type) = open(key) ?: continue
            bytes += file.length()
            if (type.startsWith("video/")) videos++ else images++
        }
        return Stats(images, videos, bytes)
    }

    /** The screen was deleted or paired again: nothing of it stays. */
    fun forget() {
        synchronized(lock) {
            token = null
            wanted = emptyList()
            front.clear()
            shares.clear()
            failedAt.clear()
            again.clear()
            dir.listFiles()?.forEach { it.delete() }
        }
    }

    private fun start() {
        synchronized(lock) {
            if (worker?.isAlive == true) return
            worker = Thread(::run, "linkivi-keeper").apply {
                isDaemon = true
                start()
            }
        }
    }

    private fun run() {
        while (true) {
            val key = synchronized(lock) {
                if (closed) return
                next() ?: run {
                    lock.wait(retryMs)
                    null
                }
            } ?: continue
            download(key)
        }
    }

    private fun next(): String? {
        val ready = { key: String -> !fileOf(key).exists() && failedAt[key].let { it == null || now() - it >= retryMs } }
        return front.firstOrNull(ready) ?: wanted.firstOrNull(ready) ?: again.firstOrNull()
    }

    private fun download(key: String) {
        val (url, bearer) = synchronized(lock) { urls[key] to token }
        if (url == null) return
        val part = File(dir, "$key.part")
        try {
            val have = if (part.exists()) part.length() else 0L
            val connection = URL(url).openConnection() as HttpURLConnection
            connection.connectTimeout = 15_000
            connection.readTimeout = silenceMs
            bearer?.let { connection.setRequestProperty("Authorization", "Bearer $it") }
            if (have > 0) connection.setRequestProperty("Range", "bytes=$have-")
            val code = connection.responseCode
            if (code == 416) part.delete()
            if (code != 200 && code != 206) throw IOException("HTTP $code")
            val append = code == 206 && have > 0
            val size = connection.contentLengthLong.takeIf { it > 0 }?.let { it + if (append) have else 0 }
            var written = if (append) have else 0L
            FileOutputStream(part, append).use { out ->
                connection.inputStream.use { input ->
                    val buffer = ByteArray(64 * 1024)
                    while (true) {
                        val count = input.read(buffer)
                        if (count < 0) break
                        if (closed) return
                        out.write(buffer, 0, count)
                        written += count
                        if (size != null) synchronized(lock) { shares[key] = written.toDouble() / size }
                    }
                }
            }
            File(dir, "$key.type").writeText(connection.contentType ?: "")
            if (!part.renameTo(fileOf(key))) throw IOException("rename")
            synchronized(lock) {
                shares.remove(key)
                failedAt.remove(key)
                front.remove(key)
                again.remove(key)
                if (wanted.isNotEmpty() && key !in wanted) delete(key)
            }
        } catch (error: IOException) {
            lastError = error.message ?: error.javaClass.simpleName
            synchronized(lock) {
                shares.remove(key)
                // A file taken again that does not come keeps its old copy: nothing to wait for.
                if (!again.remove(key)) failedAt[key] = now()
                front.remove(key)
            }
        }
    }

    private fun keptKeys(): List<String> =
        dir.listFiles()?.map(File::getName)?.filter(Kept::isKey).orEmpty()

    /** Kept files and the leftovers of a download (« <key>.part », « <key>.type »). */
    private fun storedKeys(): Set<String> =
        dir.listFiles()?.map { it.name.take(64) }?.filter(Kept::isKey)?.toSet().orEmpty()

    private fun fileOf(key: String) = File(dir, key)

    private fun delete(key: String) {
        File(dir, key).delete()
        File(dir, "$key.type").delete()
        File(dir, "$key.part").delete()
    }

    private fun absolute(url: String): String = URL(URL(server), url).toString()
}
