package com.linkivi.player

import java.util.Calendar

/** When the app looks for its update (players.md, rule 50): every night at a random minute between 3 and 4, the device's time. */
object NightTime {
    private const val HOUR = 3

    /** The milliseconds from [now] to the next night, [minute] minutes (0 to 59) after 3 o'clock. */
    fun until(now: Calendar, minute: Int): Long {
        val next = (now.clone() as Calendar).apply {
            set(Calendar.HOUR_OF_DAY, HOUR)
            set(Calendar.MINUTE, minute)
            set(Calendar.SECOND, 0)
            set(Calendar.MILLISECOND, 0)
        }
        // Not twice in the same night: from 3 o'clock on, the next one.
        if (now.get(Calendar.HOUR_OF_DAY) >= HOUR) next.add(Calendar.DAY_OF_MONTH, 1)
        return next.timeInMillis - now.timeInMillis
    }
}
