package com.linkivi.player

import com.sun.net.httpserver.HttpServer
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import java.io.File
import java.net.InetSocketAddress
import java.nio.file.Files

class MediaKeeperTest {
    private lateinit var server: HttpServer
    private lateinit var dir: File
    private val asked = java.util.concurrent.CopyOnWriteArrayList<String>()
    private val files = mutableMapOf(
        "/api/player/v1/media/1" to ("image/jpeg" to ByteArray(1_000) { 1 }),
        "/api/player/v1/media/2" to ("video/mp4" to ByteArray(300_000) { 2 }),
    )

    @Before
    fun start() {
        dir = Files.createTempDirectory("kept").toFile()
        server = HttpServer.create(InetSocketAddress("127.0.0.1", 0), 0)
        server.createContext("/") { exchange ->
            asked += "${exchange.requestURI.path} ${exchange.requestHeaders.getFirst("Authorization")} ${exchange.requestHeaders.getFirst("Range")}"
            val file = files[exchange.requestURI.path]
            if (file == null || exchange.requestHeaders.getFirst("Authorization") != "Bearer token") {
                exchange.sendResponseHeaders(if (file == null) 404 else 401, -1)
            } else {
                exchange.responseHeaders.add("Content-Type", file.first)
                exchange.sendResponseHeaders(200, file.second.size.toLong())
                exchange.responseBody.use { it.write(file.second) }
            }
            exchange.close()
        }
        server.start()
    }

    @After
    fun stop() {
        server.stop(0)
        dir.deleteRecursively()
    }

    private fun keeper(now: () -> Long = System::currentTimeMillis) =
        MediaKeeper(dir, "http://127.0.0.1:${server.address.port}/player", now)

    private fun waitFor(condition: () -> Boolean) {
        val until = System.currentTimeMillis() + 10_000
        while (!condition()) {
            check(System.currentTimeMillis() < until) { "Timed out" }
            Thread.sleep(20)
        }
    }

    @Test
    fun theFilesOfTheVersionAreDownloadedWithTheTokenAndServedFromTheDisk() {
        val keeper = keeper()
        keeper.keep("token", listOf("/api/player/v1/media/1", "/api/player/v1/media/2"))
        waitFor { keeper.stats().bytes == 301_000L }
        val local = keeper.file("/api/player/v1/media/1")
        assertTrue(local.startsWith(Kept.PATH))
        val (file, type) = keeper.open(Kept.keyOfPath(local)!!)!!
        assertEquals(1_000L, file.length())
        assertEquals("image/jpeg", type)
        assertEquals(MediaKeeper.Stats(1, 1, 301_000), keeper.stats())
        assertTrue(asked.toString(), asked.all { it.contains("Bearer token") })
    }

    @Test
    fun aFileNoLongerWantedIsDeleted() {
        val keeper = keeper()
        keeper.keep("token", listOf("/api/player/v1/media/1"))
        waitFor { keeper.file("/api/player/v1/media/1").isNotEmpty() }
        keeper.keep("token", listOf("/api/player/v1/media/2"))
        waitFor { keeper.file("/api/player/v1/media/2").isNotEmpty() }
        assertEquals(MediaKeeper.Stats(0, 1, 300_000), keeper.stats())
    }

    @Test
    fun aRefusedFileFailsThenIsTriedAgainLater() {
        var now = 0L
        val keeper = keeper { now }
        keeper.keep("token", listOf("/api/player/v1/media/9"))
        waitFor { keeper.share("/api/player/v1/media/9") < 0 }
        assertEquals("HTTP 404", keeper.lastError)
        now = 31_000
        assertEquals(0.0, keeper.share("/api/player/v1/media/9"), 0.0)
    }

    @Test
    fun everyFileIsTakenAgainAndTheOldOneStaysUntilTheNewOneIsThere() {
        val keeper = keeper()
        keeper.keep("token", listOf("/api/player/v1/media/1", "/api/player/v1/media/2"))
        waitFor { keeper.stats().bytes == 301_000L }
        assertEquals(1.0, keeper.refetched(), 0.0)
        files["/api/player/v1/media/1"] = "image/jpeg" to ByteArray(1_200) { 3 }
        files.remove("/api/player/v1/media/2")
        asked.clear()
        keeper.refetch()
        waitFor { keeper.refetched() == 1.0 }
        // The first one is new; the second one no longer comes and keeps its copy.
        assertEquals(MediaKeeper.Stats(1, 1, 301_200), keeper.stats())
        assertEquals(listOf(1, 2), asked.map { it.substringBefore(" ").last().digitToInt() })
        assertTrue(keeper.file("/api/player/v1/media/2").isNotEmpty())
    }

    @Test
    fun aClosedKeeperDownloadsNothingMore() {
        val keeper = keeper()
        keeper.close()
        keeper.keep("token", listOf("/api/player/v1/media/1"))
        Thread.sleep(200)
        assertEquals(0, asked.size)
    }

    @Test
    fun forgettingTheScreenDeletesEverything() {
        val keeper = keeper()
        keeper.keep("token", listOf("/api/player/v1/media/1"))
        waitFor { keeper.file("/api/player/v1/media/1").isNotEmpty() }
        keeper.forget()
        assertFalse(dir.listFiles()!!.any())
    }
}
