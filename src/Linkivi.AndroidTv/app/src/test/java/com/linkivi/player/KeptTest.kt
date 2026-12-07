package com.linkivi.player

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File

class KeptTest {
    @Test
    fun aKeyIsTheShaOfTheAddressAndItsPathLeadsBackToIt() {
        val key = Kept.keyOf("https://app.example/api/player/v1/media/1")
        assertEquals(64, key.length)
        assertEquals(key, Kept.keyOfPath(Kept.localPath(key)))
        assertNull(Kept.keyOfPath("/player/kept/../secret"))
        assertNull(Kept.keyOfPath("/player/player.js"))
    }

    @Test
    fun onlyTheFilesNoLongerWantedAreStale() {
        assertEquals(listOf("b"), Kept.stale(listOf("a", "b"), listOf("a", "c")))
    }

    @Test
    fun aRangeIsReadWithinTheFile() {
        assertEquals(ByteRange(100, 999), ByteRange.parse("bytes=100-", 1000))
        assertEquals(ByteRange(0, 1), ByteRange.parse("bytes=0-1", 1000))
        assertEquals(ByteRange(900, 999), ByteRange.parse("bytes=-100", 1000))
        assertEquals(ByteRange(500, 999), ByteRange.parse("bytes=500-5000", 1000))
        assertEquals(500L, ByteRange.parse("bytes=500-", 1000)!!.length)
    }

    @Test
    fun anUnreadableOrOutsideRangeGivesTheWholeFile() {
        assertNull(ByteRange.parse(null, 1000))
        assertNull(ByteRange.parse("bytes=1000-", 1000))
        assertNull(ByteRange.parse("bytes=0-1,5-6", 1000))
        assertNull(ByteRange.parse("items=0-1", 1000))
        assertNull(ByteRange.parse("bytes=x-", 1000))
    }

    @Test
    fun aRangeStreamGivesOnlyItsBytes() {
        val file = File.createTempFile("range", ".bin").apply { writeBytes(ByteArray(10) { it.toByte() }) }
        val bytes = RangeStream(file, 3, 4).use { it.readBytes() }
        assertEquals(listOf<Byte>(3, 4, 5, 6), bytes.toList())
        file.delete()
    }

    @Test
    fun theWebViewSkippingTheStartOfARangeStillReadsTheRange() {
        val file = File.createTempFile("range", ".bin").apply { writeBytes(ByteArray(10) { it.toByte() }) }
        val bytes = RangeStream(file, 3, 4).use { stream ->
            var skipped = 0L
            while (skipped < 3) skipped += stream.skip(3 - skipped)
            stream.readBytes()
        }
        assertEquals(listOf<Byte>(3, 4, 5, 6), bytes.toList())
        file.delete()
    }

    @Test
    fun fivePressesWithinThreeSecondsOpenTheSettings() {
        val taps = TapCounter()
        assertFalse((0..3).any { taps.tap(it * 500L) })
        assertTrue(taps.tap(2_000))
        assertFalse(taps.tap(2_100))
        val slow = TapCounter()
        assertFalse((0..4).any { slow.tap(it * 1_000L) })
    }

    @Test
    fun threeWrongCodesLockThePadForAMinute() {
        var now = 0L
        val guard = PinGuard({ now })
        assertEquals("wrong:2", guard.check("1111", "4821"))
        assertEquals("wrong:1", guard.check("2222", "4821"))
        assertEquals("locked:60", guard.check("3333", "4821"))
        now = 30_000
        assertEquals("locked:30", guard.check("4821", "4821"))
        now = 60_000
        assertEquals("ok", guard.check("4821", "4821"))
        assertEquals("ok", guard.check("", null))
    }

    @Test
    fun theWebViewVersionIsItsFirstNumber() {
        assertEquals(120, webViewMajor("120.0.6099.230"))
        assertNull(webViewMajor(null))
        assertNull(webViewMajor("beta"))
    }
}
