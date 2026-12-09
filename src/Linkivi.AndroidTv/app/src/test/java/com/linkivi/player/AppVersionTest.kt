package com.linkivi.player

import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class AppVersionTest {
    @Test
    fun aLaterBuildIsNewer() {
        assertTrue(AppVersion.isNewer("1.0.182", "1.0.181"))
        assertTrue(AppVersion.isNewer("1.0.1000", "1.0.999"))
        assertTrue(AppVersion.isNewer("1.1.0", "1.0.999"))
        assertTrue(AppVersion.isNewer("2.0", "1.9.9"))
    }

    @Test
    fun theSameOrAnEarlierVersionIsNotNewer() {
        assertFalse(AppVersion.isNewer("1.0.181", "1.0.181"))
        assertFalse(AppVersion.isNewer("1.0", "1.0.0"))
        assertFalse(AppVersion.isNewer("1.0.180", "1.0.181"))
    }

    @Test
    fun anUnreadableVersionIsNeverOffered() {
        assertFalse(AppVersion.isNewer(null, "1.0.1"))
        assertFalse(AppVersion.isNewer("", "1.0.1"))
        assertFalse(AppVersion.isNewer("1.0.x", "1.0.1"))
        assertFalse(AppVersion.isNewer("99999999999999999999.0", "1.0.1"))
    }
}
