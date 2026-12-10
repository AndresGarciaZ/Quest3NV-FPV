package com.nv.uvc

import org.junit.Assert.assertEquals
import org.junit.Test

/** Exposure values are in UVC units of 100 µs; 166 = 16.6 ms = one frame at 60 fps. */
class ExposureLadderTest {

    @Test fun staysAtTopWhenSteppingUpFromMax() = assertEquals(166, ExposureLadder.step(166, +1))

    @Test fun staysAtBottomWhenSteppingDownFromMin() = assertEquals(1, ExposureLadder.step(1, -1))

    // 30 is between rungs 20 and 40: up goes to the next rung above, down to the next below.
    @Test fun offLadderValueStepsUpToNextRung() = assertEquals(40, ExposureLadder.step(30, +1))

    @Test fun offLadderValueStepsDownToNextRung() = assertEquals(20, ExposureLadder.step(30, -1))

    // Anything above 166 would make the camera drop below 60 fps: clamp it.
    @Test fun outOfRangeValueIsClampedToMax() = assertEquals(166, ExposureLadder.step(500, 0))
    // ---- Frame-rate-aware ceiling (Task 5): exposure can't be longer than one frame.

    @Test
    fun maxForIsOneFrameTimeIn100usUnits() {
        assertEquals(333, ExposureLadder.maxFor(30))   // 33.3 ms
        assertEquals(166, ExposureLadder.maxFor(60))   // 16.6 ms
    }

    @Test
    fun at30fpsTheLadderReachesOneThirtieth() {
        assertEquals(333, ExposureLadder.step(166, +1, ExposureLadder.maxFor(30)))
        assertEquals(333, ExposureLadder.step(333, +1, ExposureLadder.maxFor(30)))
        assertEquals(166, ExposureLadder.step(333, -1, ExposureLadder.maxFor(30)))
    }

    @Test
    fun at60fpsTheLadderStopsAtOneSixtieth() {
        assertEquals(166, ExposureLadder.step(166, +1, ExposureLadder.maxFor(60)))
        assertEquals(166, ExposureLadder.step(333, 0, ExposureLadder.maxFor(60)))
    }

    // ---- add-nv-auto-gain: hard ceiling depends on low-light ("dim") compensation.

    @Test
    fun hardMaxWithoutDimIsOneFrame() {
        assertEquals(333, ExposureLadder.hardMax(30, dim = false))
        assertEquals(500, ExposureLadder.hardMax(20, dim = false))   // 50 ms at 20 fps
    }

    @Test
    fun hardMaxWithDimIs200ms() = assertEquals(2000, ExposureLadder.hardMax(30, dim = true))

    @Test
    fun at20fpsTheLadderReachesFiftyMs() =
        assertEquals(500, ExposureLadder.step(333, +1, ExposureLadder.maxFor(20)))

    @Test
    fun withDimTheLadderContinuesPastOneFrame() {
        val max = ExposureLadder.hardMax(30, dim = true)
        assertEquals(666, ExposureLadder.step(500, +1, max))
        assertEquals(2000, ExposureLadder.step(2000, +1, max))
    }
}
