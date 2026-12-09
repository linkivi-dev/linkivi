package com.linkivi.player

/** Versions of the app such as « 1.0.181 » (players.md, rule 27 bis): compared number by number. */
object AppVersion {
    private val pattern = Regex("""^\d{1,9}(\.\d{1,9}){1,3}$""")

    fun isValid(version: String?): Boolean = version != null && pattern.matches(version)

    /** True when [offered] is a later version than [mine]; false for anything unreadable. */
    fun isNewer(offered: String?, mine: String): Boolean {
        if (!isValid(offered) || !isValid(mine)) return false
        val a = offered!!.split('.').map(String::toLong)
        val b = mine.split('.').map(String::toLong)
        for (i in 0 until maxOf(a.size, b.size)) {
            val x = a.getOrElse(i) { 0 }
            val y = b.getOrElse(i) { 0 }
            if (x != y) return x > y
        }
        return false
    }
}
