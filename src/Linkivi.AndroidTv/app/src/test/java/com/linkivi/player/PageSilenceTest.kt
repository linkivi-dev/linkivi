package com.linkivi.player

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class PageSilenceTest {
    private val silence = PageSilence(20)

    @Test
    fun aPageThatAnswersIsNeverTooLong() {
        silence.watch("page", 0)
        silence.answered(15)
        assertFalse(silence.isTooLong(30))
        assertTrue(silence.isTooLong(35))
    }

    @Test
    fun withoutAPageTheSilenceDoesNotCount() {
        assertFalse(silence.isTooLong(1_000))
        silence.watch("page", 0)
        silence.watch("", 5)
        assertFalse(silence.isTooLong(1_000))
    }

    @Test
    fun thePageThatFrozeIsToldOnce() {
        silence.watch("page", 0)
        silence.freeze()
        assertFalse(silence.isTooLong(1_000))
        assertEquals("page", silence.takeFrozen())
        assertEquals("", silence.takeFrozen())
    }
}
