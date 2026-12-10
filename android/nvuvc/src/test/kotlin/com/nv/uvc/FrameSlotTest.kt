package com.nv.uvc

import org.junit.Assert.assertEquals
import org.junit.Assert.fail
import org.junit.Test
import java.nio.ByteBuffer
import java.util.concurrent.atomic.AtomicBoolean
import kotlin.concurrent.thread

/**
 * FrameSlot hands frames from the camera thread (writer) to the render thread
 * (reader). These tests pin down the contract the rest of the app relies on.
 */
class FrameSlotTest {

    @Test
    fun readWithoutWriteReturnsMinusOne() {
        val slot = FrameSlot(4)
        assertEquals(-1L, slot.readLatest(ByteArray(4)))
    }

    @Test
    fun returnsNewestOfSeveralWrites() {
        // The reader only ever wants the *latest* frame; older ones are dropped.
        val slot = FrameSlot(4)
        slot.write({ it.fill(1) }, timestampNs = 1)
        slot.write({ it.fill(2) }, timestampNs = 2)
        slot.write({ it.fill(3) }, timestampNs = 3)

        val dst = ByteArray(4)
        assertEquals(3L, slot.readLatest(dst))
        dst.forEach { assertEquals(3.toByte(), it) }
    }

    // ---- ByteBuffer overload (Task 4): Unity hands us a direct ByteBuffer that wraps
    // the texture's own CPU memory, so the frame is copied straight into the texture.

    @Test
    fun readsNewestFrameIntoDirectByteBuffer() {
        val slot = FrameSlot(4)
        slot.write({ it.fill(7) }, timestampNs = 42)
        val dst = ByteBuffer.allocateDirect(4)
        assertEquals(42L, slot.readLatest(dst))
        for (i in 0 until 4) assertEquals(7.toByte(), dst.get(i))
    }

    @Test
    fun byteBufferPositionIsResetSoItCanBeReusedEveryFrame() {
        val slot = FrameSlot(4)
        val dst = ByteBuffer.allocateDirect(4)
        slot.write({ it.fill(1) }, timestampNs = 1)
        slot.readLatest(dst)
        slot.write({ it.fill(2) }, timestampNs = 2)
        assertEquals(2L, slot.readLatest(dst))   // would overflow if position stayed at 4
        assertEquals(0, dst.position())
        assertEquals(2.toByte(), dst.get(3))
    }

    @Test
    fun byteBufferWithoutNewFrameReturnsMinusOne() {
        assertEquals(-1L, FrameSlot(4).readLatest(ByteBuffer.allocateDirect(4)))
    }

    @Test(expected = IllegalArgumentException::class)
    fun byteBufferTooSmallIsRejected() {
        FrameSlot(4).readLatest(ByteBuffer.allocateDirect(3))
    }

    @Test
    fun secondReadWithoutNewWriteReturnsMinusOne() {
        // -1 means "nothing new": Unity then skips re-uploading the same texture.
        val slot = FrameSlot(4)
        slot.write({ it.fill(7) }, timestampNs = 10)
        assertEquals(10L, slot.readLatest(ByteArray(4)))
        assertEquals(-1L, slot.readLatest(ByteArray(4)))
    }

    @Test
    fun concurrentWriterNeverTears() {
        // "Tearing" = the reader sees half of frame N and half of frame N+1.
        // The writer fills every frame with one value, so any non-uniform
        // buffer the reader gets is proof of a torn (half-written) frame.
        val size = 64 * 1024 // big enough that a copy takes real time
        val slot = FrameSlot(size)
        val writerDone = AtomicBoolean(false)

        val writer = thread(name = "camera-writer") {
            for (i in 1..10_000) {
                slot.write({ buf -> buf.fill(i.toByte()) }, timestampNs = i.toLong())
            }
            writerDone.set(true)
        }

        val dst = ByteArray(size)
        var reads = 0
        while (!writerDone.get()) {
            if (slot.readLatest(dst) >= 0) {
                reads++
                val first = dst[0]
                for (b in dst) if (b != first) fail("torn frame after $reads reads: saw $first and $b")
            }
        }
        writer.join()
        // Sanity check that the test really ran reads alongside the writer.
        if (reads == 0) fail("reader never got a frame while the writer ran")
    }
}
