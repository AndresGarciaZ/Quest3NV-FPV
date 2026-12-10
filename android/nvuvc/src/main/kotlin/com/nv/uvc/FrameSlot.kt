package com.nv.uvc

import java.nio.ByteBuffer
import java.util.concurrent.atomic.AtomicInteger

/**
 * Hands the newest camera frame from one thread to another without either side waiting.
 *
 * ## The problem
 *
 * Two threads touch frame data at the same time:
 *
 *  - **Writer:** the USB camera library's callback thread. It gets a new frame about
 *    every 16.7 ms (60 fps) and must return quickly, or the camera starts dropping frames.
 *  - **Reader:** Unity's render thread (or the sample app's UI thread). Once per
 *    display refresh (72–120 Hz on Quest 3) it wants "whatever is newest" to upload
 *    as a texture.
 *
 * With a single shared buffer, the reader could copy it while the writer is halfway
 * through overwriting it. The picture would then be half old frame, half new one:
 * a **torn frame**. A lock (`synchronized`) prevents that, but makes one side wait
 * for the other, and a camera thread that waits on the renderer drops frames and
 * adds latency. For a night-vision viewer, latency is the thing we care about most.
 *
 * ## The fix: triple buffering
 *
 * There are three buffers of identical size. At any moment each has exactly one role:
 *
 * ```
 *   BACK    – owned by the writer only; it is being filled right now.
 *   MIDDLE  – the "mailbox": the most recently *finished* frame, owned by nobody.
 *   FRONT   – owned by the reader only; it is being copied out right now.
 * ```
 *
 * Only *which buffer has which role* ever changes; frame data is never copied
 * between buffers. Roles change by **swapping indices** in a single atomic operation:
 *
 * ```
 *   write():  fill BACK  ──►  swap(BACK ⇄ MIDDLE), set NEW flag
 *   read():   if NEW flag: swap(FRONT ⇄ MIDDLE), clear NEW flag  ──►  copy FRONT out
 * ```
 *
 * Because the writer only touches BACK and the reader only touches FRONT, they never
 * touch the same bytes at the same time, so frames cannot tear. Neither side waits:
 * an atomic swap takes nanoseconds and never blocks.
 *
 * If the writer delivers several frames between two reads, each one replaces the
 * mailbox and the older frames are simply overwritten (dropped). That is what we
 * want: the viewer should always show the *newest* image, never a queued old one.
 *
 * ## Why one AtomicInteger is enough
 *
 * The mailbox state is a single `Int` holding two things:
 *
 * ```
 *   bits 0-1 : index (0, 1 or 2) of the buffer currently in the MIDDLE role
 *   bit  2   : NEW_FRAME flag, set when the writer published a frame the reader
 *              has not taken yet
 * ```
 *
 * `AtomicInteger.getAndSet(x)` stores `x` and returns the previous value as one
 * indivisible step, so a thread "trades" its buffer for the mailbox buffer in one
 * move. On the JVM it also acts as a memory barrier: every byte the writer wrote
 * into BACK *before* `getAndSet` is guaranteed visible to the reader *after* its own
 * `getAndSet` returns that index. Without that guarantee the reader's CPU core
 * could still see stale cached bytes, even with correct index logic.
 *
 * ## Contract
 *
 *  - Exactly **one** writer thread and **one** reader thread. That is the camera
 *    case; with more of either, two threads could own the same buffer.
 *  - [write] and [readLatest] never block and never allocate.
 *
 * @param size bytes per frame, e.g. `1920 * 1080` for 8-bit luma at 1080p.
 */
class FrameSlot(val size: Int) {

    init {
        require(size > 0) { "frame size must be positive, was $size" }
    }

    // All memory is allocated once, here. Allocating 2 MB per frame at 60 fps
    // would make the garbage collector pause the app, which shows up as stutter.
    private val buffers = Array(3) { ByteArray(size) }

    // Camera timestamp of the frame held in each buffer. It travels with its
    // buffer through the swaps, so the reader can measure latency per frame.
    private val timestamps = LongArray(3)

    // Index of the buffer the writer currently owns. Only the writer reads or
    // writes this field, so it needs no synchronisation.
    private var back = 0

    // Index of the buffer the reader currently owns. Only the reader touches it.
    private var front = 1

    // The mailbox: MIDDLE index (bits 0-1) + NEW_FRAME flag (bit 2).
    // It starts holding buffer 2 with no new frame.
    private val middle = AtomicInteger(2)

    /**
     * Publish one frame. Called on the camera thread.
     *
     * @param fill fills the buffer it is given with the new frame's bytes. The
     *   buffer is [size] bytes long and contains an older frame; overwrite all of it.
     *   Do not keep a reference to it after `fill` returns: once published, the
     *   buffer belongs to the reader.
     * @param timestampNs when the camera produced the frame (`System.nanoTime()`
     *   clock), returned later by [readLatest].
     */
    fun write(fill: (ByteArray) -> Unit, timestampNs: Long) {
        // 1. Fill our private BACK buffer. The reader cannot see it, so this may
        //    take as long as it needs.
        fill(buffers[back])
        timestamps[back] = timestampNs

        // 2. Publish: put BACK into the mailbox with the NEW flag, and take
        //    whatever buffer was in the mailbox as our next BACK. If the reader
        //    never took the previous frame, it gets overwritten next time:
        //    stale frames are dropped, never queued.
        val previous = middle.getAndSet(back or NEW_FRAME)
        back = previous and INDEX_MASK
    }

    /**
     * Copy the newest complete frame into [dst]. Called on the render thread.
     *
     * @param dst destination, at least [size] bytes. Reuse the same array every
     *   frame, to avoid allocating.
     * @return the frame's timestamp, or `-1` when no new frame has arrived since
     *   the last call. In that case [dst] is left untouched and the caller can
     *   skip its texture upload.
     */
    fun readLatest(dst: ByteArray): Long {
        require(dst.size >= size) { "dst holds ${dst.size} bytes, frame needs $size" }
        if (!takeNewest()) return -1L
        // FRONT is now ours alone until the next readLatest(), so copying is safe
        // even while the writer keeps filling BACK.
        System.arraycopy(buffers[front], 0, dst, 0, size)
        return timestamps[front]
    }

    /**
     * Same as the ByteArray version, but copies into a [ByteBuffer]. Unity passes a
     * *direct* ByteBuffer that wraps the texture's own CPU memory
     * (`AndroidJNI.NewDirectByteBuffer(texture.GetPixelData<byte>(0))`), so the frame
     * lands straight in the texture with no extra copy and no allocation.
     * The buffer's position is left at 0 so the same buffer can be reused every frame.
     */
    fun readLatest(dst: ByteBuffer): Long {
        require(dst.capacity() >= size) { "dst holds ${dst.capacity()} bytes, frame needs $size" }
        if (!takeNewest()) return -1L
        dst.clear()                         // position 0, limit = capacity
        dst.put(buffers[front], 0, size)
        dst.clear()                         // back to position 0 for the next frame
        return timestamps[front]
    }

    /**
     * If the writer published a frame we haven't taken yet, swap it into FRONT and
     * return true. Shared by both readLatest overloads so the lock-free hand-over
     * exists exactly once.
     */
    private fun takeNewest(): Boolean {
        // Cheap check first: if nothing new was published, leave the buffers alone.
        if (middle.get() and NEW_FRAME == 0) return false

        // Take the mailbox buffer and leave our old FRONT there, with the NEW flag
        // cleared. If the writer published again between the check above and this
        // line, we simply receive that even newer frame. Still correct.
        val previous = middle.getAndSet(front)
        front = previous and INDEX_MASK
        return true
    }

    private companion object {
        const val INDEX_MASK = 0b011 // bits 0-1: which buffer is MIDDLE
        const val NEW_FRAME = 0b100  // bit 2: mailbox holds a frame the reader has not taken
    }
}
