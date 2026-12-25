package com.linkivi.player

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class PageSilenceTest {
    private val silence = PageSilence(2)

    @Test
    fun aPageThatAnswersIsNeverTooSilent() {
        silence.watch("page")
        repeat(10) {
            assertTrue(silence.mayAsk())
            silence.answered()
        }
        assertTrue(silence.mayAsk())
        assertTrue(silence.mayAsk())
        assertFalse(silence.mayAsk())
    }

    @Test
    fun withoutAPageTheSilenceDoesNotCount() {
        repeat(10) { assertTrue(silence.mayAsk()) }
        silence.watch("page")
        silence.watch("")
        repeat(10) { assertTrue(silence.mayAsk()) }
    }

    @Test
    fun thePageThatFrozeIsToldOnce() {
        silence.watch("page")
        silence.freeze()
        assertTrue(silence.mayAsk())
        assertEquals("page", silence.takeFrozen())
        assertEquals("", silence.takeFrozen())
    }
}
