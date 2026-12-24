package com.linkivi.player

import org.junit.Assert.assertEquals
import org.junit.Test
import java.util.Calendar
import java.util.GregorianCalendar

class NightTimeTest {
    private val minute = 60_000L
    private val hour = 60 * minute

    private fun at(hours: Int, minutes: Int) = GregorianCalendar(2026, Calendar.JANUARY, 12, hours, minutes)

    @Test
    fun theUpdateIsLookedForBetweenThreeAndFour() {
        assertEquals(2 * hour + 10 * minute, NightTime.until(at(1, 0), 10))
        assertEquals(13 * hour + 59 * minute, NightTime.until(at(14, 0), 59))
    }

    @Test
    fun neverTwiceInTheSameNight() {
        assertEquals(24 * hour + 25 * minute, NightTime.until(at(3, 5), 30))
    }
}
