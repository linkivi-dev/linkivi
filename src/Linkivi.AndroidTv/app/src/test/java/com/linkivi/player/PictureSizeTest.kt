package com.linkivi.player

import org.junit.Assert.assertEquals
import org.junit.Test

class PictureSizeTest {
    @Test
    fun theLongestSideIsBroughtDownAndNothingIsMadeLarger() {
        assertEquals(960 to 540, PictureSize.of(3840, 2160, 960))
        assertEquals(540 to 960, PictureSize.of(1080, 1920, 960))
        assertEquals(800 to 480, PictureSize.of(800, 480, 960))
    }
}
