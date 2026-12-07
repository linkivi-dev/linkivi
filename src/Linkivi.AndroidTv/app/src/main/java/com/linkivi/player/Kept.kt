package com.linkivi.player

import java.io.File
import java.io.InputStream
import java.io.RandomAccessFile
import java.security.MessageDigest

/** The files kept on the app's disk: one per media address, named by its SHA-256 (players.md, rule 23; ADR 0023). */
object Kept {
    /** Where the WebView finds a kept file, on the server's own address: the app answers before the network. */
    const val PATH = "/player/kept/"

    fun keyOf(url: String): String =
        MessageDigest.getInstance("SHA-256").digest(url.toByteArray()).joinToString("") { "%02x".format(it) }

    fun isKey(name: String): Boolean = name.length == 64 && name.all { it in '0'..'9' || it in 'a'..'f' }

    fun localPath(key: String): String = PATH + key

    fun keyOfPath(path: String?): String? =
        path?.takeIf { it.startsWith(PATH) }?.removePrefix(PATH)?.takeIf(::isKey)

    /** The kept files no longer wanted. */
    fun stale(kept: Collection<String>, wanted: Collection<String>): List<String> {
        val keep = wanted.toSet()
        return kept.filter { it !in keep }
    }
}

/** A byte range asked by the WebView, mostly for videos: « bytes=100- », « bytes=100-199 » or « bytes=-500 ». */
data class ByteRange(val start: Long, val end: Long) {
    val length: Long get() = end - start + 1

    companion object {
        /** The range within a file of [size] bytes; null for the whole file, an unreadable header or a range outside the file. */
        fun parse(header: String?, size: Long): ByteRange? {
            val spec = header?.trim()?.takeIf { it.startsWith("bytes=") }?.removePrefix("bytes=") ?: return null
            if (',' in spec || size <= 0) return null
            val dash = spec.indexOf('-').takeIf { it >= 0 } ?: return null
            val first = spec.substring(0, dash).trim()
            val last = spec.substring(dash + 1).trim()
            val range = when {
                first.isEmpty() -> last.toLongOrNull()?.takeIf { it > 0 }?.let { ByteRange(maxOf(0, size - it), size - 1) }
                else -> first.toLongOrNull()?.let { start ->
                    val end = if (last.isEmpty()) size - 1 else last.toLongOrNull() ?: return null
                    ByteRange(start, minOf(end, size - 1))
                }
            }
            return range?.takeIf { it.start in 0 until size && it.end >= it.start }
        }
    }
}

/**
 * [length] bytes of [file] from [start]: what a range answer sends. The WebView skips [start] bytes of an answered range
 * itself (Chromium 40739128): those skips are counted, not taken from the file, so the bytes read stay those of the range
 * whether the WebView skips or not.
 */
class RangeStream(file: File, start: Long, private var left: Long) : InputStream() {
    private val source = RandomAccessFile(file, "r").also { it.seek(start) }
    private var skippable = start

    override fun skip(n: Long): Long {
        if (n <= 0) return 0
        val skipped = minOf(n, skippable)
        skippable -= skipped
        if (skipped > 0) return skipped
        val moved = minOf(n, left)
        source.seek(source.filePointer + moved)
        left -= moved
        return moved
    }

    override fun read(): Int {
        if (left <= 0) return -1
        skippable = 0
        val value = source.read()
        if (value >= 0) left--
        return value
    }

    override fun read(buffer: ByteArray, offset: Int, length: Int): Int {
        if (left <= 0) return -1
        skippable = 0
        val count = source.read(buffer, offset, minOf(length.toLong(), left).toInt())
        if (count > 0) left -= count
        return count
    }

    override fun close() = source.close()
}

/** Five presses on OK within 3 seconds open the hidden settings (players.md, rule 25). */
class TapCounter(private val taps: Int = 5, private val windowMs: Long = 3_000) {
    private val times = ArrayDeque<Long>()

    fun tap(at: Long): Boolean {
        times.addLast(at)
        while (times.size > taps) times.removeFirst()
        if (times.size == taps && at - times.first() <= windowMs) {
            times.clear()
            return true
        }
        return false
    }
}

/** Three wrong codes lock the pad for a minute (players.md, rule 25). */
class PinGuard(private val now: () -> Long, private val tries: Int = 3, private val lockMs: Long = 60_000) {
    private var wrong = 0
    private var lockedUntil = 0L

    /** « ok », « wrong:<tries left> » or « locked:<seconds> »; without a known code, the settings open. */
    fun check(typed: String, expected: String?): String {
        val at = now()
        if (at < lockedUntil) return "locked:${(lockedUntil - at + 999) / 1000}"
        if (expected.isNullOrEmpty() || typed == expected) {
            wrong = 0
            return "ok"
        }
        wrong++
        if (wrong >= tries) {
            wrong = 0
            lockedUntil = at + lockMs
            return "locked:${lockMs / 1000}"
        }
        return "wrong:${tries - wrong}"
    }
}

/** The major version of the WebView (« 120.0.6099.230 » → 120); the app needs 80 or more (players.md, rule 20). */
fun webViewMajor(versionName: String?): Int? = versionName?.takeWhile(Char::isDigit)?.toIntOrNull()

const val WEBVIEW_MIN = 80
