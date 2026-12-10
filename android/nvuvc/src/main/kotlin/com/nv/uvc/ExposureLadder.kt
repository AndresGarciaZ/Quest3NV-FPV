package com.nv.uvc

/**
 * Exposure steps for the controller's right stick (left/right).
 *
 * UVC absolute exposure is in units of 100 µs. An exposure can't be longer than one
 * frame: at 30 fps a frame lasts 33.3 ms, so the ceiling is **333**; at 60 fps it is
 * **166** (16.6 ms). Anything longer makes the camera lower its frame rate, which
 * adds lag and motion blur ([maxFor] computes the ceiling for a frame rate).
 *
 * The steps roughly double each time (one photographic "stop" per press), from
 * 0.1 ms for bright scenes to one full frame for darkness.
 */
object ExposureLadder {

    // 500 = one frame at 20 fps; 666..2000 are only reachable with low-light ("dim")
    // compensation on, when the camera is allowed to lower its frame rate.
    val STEPS_100US: IntArray = intArrayOf(1, 2, 5, 10, 20, 40, 80, 166, 333, 500, 666, 1000, 2000)

    /** Longest exposure with dim compensation on: 200 ms (the camera then runs at ~5 fps). */
    const val DIM_MAX = 2000

    private val MIN = STEPS_100US.first()

    /** Ceiling used when no frame rate is given: 60 fps, the strictest supported mode. */
    const val DEFAULT_MAX = 166

    /** Longest exposure (100 µs units) that still fits in one frame at [fps]. */
    fun maxFor(fps: Int): Int = 10_000 / fps.coerceAtLeast(1)

    /**
     * Hard exposure ceiling. Dim compensation OFF: one frame ([maxFor]), so the frame rate
     * stays constant. ON: [DIM_MAX]; the camera stretches its frame period to fit.
     */
    fun hardMax(fps: Int, dim: Boolean): Int = if (dim) DIM_MAX else maxFor(fps)

    /**
     * Next exposure after one stick press.
     *
     * @param current present exposure (100 µs units). May be off the ladder, e.g. a
     *   value the camera reported after auto-exposure.
     * @param dir `+1` = longer, `-1` = shorter, `0` = snap to the nearest step.
     * @param max ceiling for the current frame rate ([maxFor]); steps above it are skipped.
     * @return a value from [STEPS_100US] that is ≤ [max].
     *
     * From an off-ladder value, `+1` goes to the next step above it and `-1` to the
     * next step below it, so one press always moves in the direction pressed.
     */
    fun step(current: Int, dir: Int, max: Int = DEFAULT_MAX): Int {
        val steps = STEPS_100US.filter { it <= max }
        val top = steps.last()
        val c = current.coerceIn(MIN, top)
        return when {
            dir > 0 -> steps.firstOrNull { it > c } ?: top
            dir < 0 -> steps.lastOrNull { it < c } ?: MIN
            // Nearest step; on a tie the later (longer) step wins.
            else -> steps.minWith(compareBy<Int> { kotlin.math.abs(it - c) }.thenByDescending { it })
        }
    }
}
