package com.linkivi.player

import android.content.Context
import android.graphics.Bitmap
import android.graphics.Color
import android.graphics.SurfaceTexture
import android.media.AudioAttributes
import android.media.MediaMetadataRetriever
import android.media.MediaPlayer
import android.os.Handler
import android.os.Looper
import android.util.Base64
import android.view.Surface
import android.view.TextureView
import android.widget.FrameLayout
import org.json.JSONObject
import java.io.ByteArrayOutputStream
import java.io.File
import java.io.FileInputStream
import java.util.concurrent.ConcurrentHashMap
import kotlin.math.roundToInt

/**
 * The videos played by Android itself, under the page, for a WebView that reads no H.264 (players.md, rule 23 bis; ADR 0049).
 * The page says what to play and where; it draws its fades and widgets above. The bridge calls from its own thread: the
 * views and the players live on the main one.
 */
class NativeVideos(private val context: Context, private val keeper: MediaKeeper) {
    /** Under the WebView, black where the page is transparent and no video plays. */
    val view = FrameLayout(context).apply { setBackgroundColor(Color.BLACK) }

    private val main = Handler(Looper.getMainLooper())
    private val videos = ConcurrentHashMap<Int, NativeVideo>()

    fun open(id: Int, source: String) {
        close(id)
        val video = NativeVideo(context, id)
        videos[id] = video
        main.post { video.open(view, fileOf(source)) }
    }

    fun play(id: Int) = on(id) { it.play(main) }

    fun pause(id: Int) = on(id) { it.pause(main) }

    fun seek(id: Int, seconds: Double) = on(id) { it.seek(main, seconds) }

    fun volume(id: Int, volume: Double) = on(id) { it.volume(main, volume.toFloat()) }

    fun place(id: Int, place: String) = on(id) { video ->
        val at = JSONObject(place)
        main.post { video.place(at) }
    }

    fun state(id: Int): String = (videos[id]?.state() ?: JSONObject().put("status", "failed").put("error", "closed")).toString()

    fun close(id: Int) {
        val video = videos.remove(id) ?: return
        main.post { video.close(view) }
    }

    /** The page starts again: nothing of the previous one plays on. */
    fun closeAll() = videos.keys.toList().forEach(::close)

    /** A small picture of the video at [seconds], as a data address, for the blurred backdrop; "" when there is none. */
    fun frame(source: String, seconds: Double): String {
        val file = fileOf(source) ?: return ""
        val retriever = MediaMetadataRetriever()
        return try {
            retriever.setDataSource(file.path)
            val at = (seconds * 1_000_000).toLong()
            val picture = retriever.getScaledFrameAtTime(at, MediaMetadataRetriever.OPTION_CLOSEST_SYNC, 160, 160) ?: return ""
            val bytes = ByteArrayOutputStream()
            picture.compress(Bitmap.CompressFormat.JPEG, 70, bytes)
            "data:image/jpeg;base64," + Base64.encodeToString(bytes.toByteArray(), Base64.NO_WRAP)
        } catch (_: RuntimeException) {
            ""
        } finally {
            retriever.release()
        }
    }

    private fun on(id: Int, act: (NativeVideo) -> Unit) {
        videos[id]?.let(act)
    }

    private fun fileOf(source: String): File? = Kept.keyOfPath(source)?.let(keeper::open)?.first
}

/** One video: its Android player and the view it draws in. What the page reads back is volatile; the rest is the main thread's. */
private class NativeVideo(context: Context, private val order: Int) {
    private val texture = TextureView(context)
    private val box = FrameLayout(context).apply {
        // A view of no opacity is never drawn, and its surface then never comes.
        alpha = HIDDEN
        z = order.toFloat()
        addView(texture)
    }
    @Volatile private var player: MediaPlayer? = null
    private var surface: Surface? = null
    private var seekingTo: Double? = null
    private var sound = 0f

    @Volatile private var prepared = false
    @Volatile private var status = "loading"
    @Volatile private var error = ""
    @Volatile private var wanted: Double? = null
    @Volatile private var wantsPlay = false
    @Volatile private var playing = false
    @Volatile private var ended = false
    @Volatile private var width = 0
    @Volatile private var height = 0
    @Volatile private var duration = 0.0

    fun open(parent: FrameLayout, file: File?) {
        if (file == null) return fail("not kept")
        parent.addView(box, FrameLayout.LayoutParams(FrameLayout.LayoutParams.MATCH_PARENT, FrameLayout.LayoutParams.MATCH_PARENT))
        texture.surfaceTextureListener = object : TextureView.SurfaceTextureListener {
            override fun onSurfaceTextureAvailable(drawn: SurfaceTexture, width: Int, height: Int) {
                surface = Surface(drawn)
                player?.setSurface(surface)
                settle()
            }

            override fun onSurfaceTextureSizeChanged(drawn: SurfaceTexture, width: Int, height: Int) = Unit

            override fun onSurfaceTextureDestroyed(drawn: SurfaceTexture): Boolean = true

            override fun onSurfaceTextureUpdated(drawn: SurfaceTexture) = Unit
        }
        val opened = MediaPlayer()
        player = opened
        opened.setAudioAttributes(
            AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_MEDIA).setContentType(AudioAttributes.CONTENT_TYPE_MOVIE).build(),
        )
        opened.setOnVideoSizeChangedListener { _, w, h ->
            width = w
            height = h
        }
        opened.setOnPreparedListener {
            prepared = true
            width = it.videoWidth
            height = it.videoHeight
            duration = it.duration / 1000.0
            it.setVolume(sound, sound)
            settle()
        }
        opened.setOnSeekCompleteListener {
            if (wanted == seekingTo) wanted = null
            seekingTo = null
            settle()
        }
        opened.setOnCompletionListener {
            playing = false
            if (wanted == null) {
                wantsPlay = false
                ended = true
            }
        }
        opened.setOnErrorListener { _, what, extra ->
            fail("MediaPlayer $what $extra")
            true
        }
        runCatching {
            FileInputStream(file).use { opened.setDataSource(it.fd) }
            opened.prepareAsync()
        }.onFailure { fail(it.message ?: it.javaClass.simpleName) }
    }

    fun play(main: Handler) {
        ended = false
        wantsPlay = true
        main.post(::settle)
    }

    fun pause(main: Handler) {
        wantsPlay = false
        main.post {
            if (playing && !wantsPlay) {
                playing = false
                player?.pause()
            }
        }
    }

    fun seek(main: Handler, seconds: Double) {
        ended = false
        wanted = seconds
        main.post(::settle)
    }

    fun volume(main: Handler, volume: Float) {
        main.post {
            sound = volume
            if (prepared) player?.setVolume(volume, volume)
        }
    }

    /** The layer of the page (middle, size, turn, opacity) and the picture inside it, in pixels. */
    fun place(at: JSONObject) {
        val layer = FrameLayout.LayoutParams(at.pixels("width"), at.pixels("height"))
        if (box.layoutParams?.width != layer.width || box.layoutParams?.height != layer.height) box.layoutParams = layer
        box.pivotX = layer.width / 2f
        box.pivotY = layer.height / 2f
        box.x = at.number("x") - layer.width / 2f
        box.y = at.number("y") - layer.height / 2f
        box.rotation = at.number("angle")
        box.scaleX = at.number("scaleX")
        box.scaleY = at.number("scaleY")
        box.alpha = maxOf(HIDDEN, at.number("alpha"))
        val picture = at.getJSONObject("picture")
        texture.layoutParams = FrameLayout.LayoutParams(picture.pixels("width"), picture.pixels("height")).apply {
            leftMargin = picture.pixels("left")
            topMargin = picture.pixels("top")
        }
    }

    fun state(): JSONObject = JSONObject()
        .put("status", status)
        .put("playing", playing)
        .put("ended", ended)
        .put("time", wanted ?: position())
        .put("duration", duration)
        .put("width", width)
        .put("height", height)
        .put("error", error)

    /** Asked before it is prepared, a player reports an error. */
    private fun position(): Double = if (prepared) runCatching { player?.currentPosition?.div(1000.0) }.getOrNull() ?: 0.0 else 0.0

    fun close(parent: FrameLayout) {
        prepared = false
        playing = false
        player?.release()
        player = null
        surface?.release()
        surface = null
        parent.removeView(box)
    }

    /** Goes where the page asked, then plays when it asked to: once the file is read and the view is there. */
    private fun settle() {
        val ready = player ?: return
        if (!prepared || surface == null || status == "failed" || seekingTo != null) return
        val target = wanted
        if (target != null) {
            seekingTo = target
            ready.seekTo((target * 1000).toLong(), MediaPlayer.SEEK_CLOSEST)
            return
        }
        status = "ready"
        if (wantsPlay && !playing) {
            ready.start()
            playing = true
        }
    }

    private fun fail(why: String) {
        error = why
        playing = false
        status = "failed"
    }

    private fun JSONObject.number(name: String): Float = getDouble(name).toFloat()

    private fun JSONObject.pixels(name: String): Int = getDouble(name).roundToInt()

    private companion object {
        const val HIDDEN = 0.01f
    }
}
