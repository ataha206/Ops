package com.rocafleet.teltonikasim

import android.app.Notification
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.app.Service
import android.content.Intent
import android.location.Location
import android.os.Build
import android.os.IBinder
import androidx.core.app.NotificationCompat
import com.google.android.gms.location.FusedLocationProviderClient
import com.google.android.gms.location.LocationServices
import com.google.android.gms.location.Priority
import com.google.android.gms.tasks.CancellationTokenSource
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.delay
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import kotlinx.coroutines.tasks.await
import kotlin.math.roundToInt

/**
 * Foreground service: Fused GPS (position, speed, bearing / movement course) → Codec 8 every 10s.
 */
class TelemetryForegroundService : Service() {

    private val job = SupervisorJob()
    private val scope = CoroutineScope(job + Dispatchers.Default)
    private lateinit var fused: FusedLocationProviderClient

    private var loopJob: Job? = null

    private var host: String = ""
    private var port: Int = 5027
    private var imei: String = ""

    private var lastLat: Double? = null
    private var lastLon: Double? = null
    private var lastCourse: Int = 0

    override fun onCreate() {
        super.onCreate()
        fused = LocationServices.getFusedLocationProviderClient(this)
        createChannel()
    }

    override fun onBind(intent: Intent?): IBinder? = null

    override fun onStartCommand(intent: Intent?, flags: Int, startId: Int): Int {
        when (intent?.action) {
            ACTION_STOP -> {
                stopLoop()
                stopForeground(STOP_FOREGROUND_REMOVE)
                stopSelf()
                sendBroadcast(Intent(ACTION_STREAM_STOPPED).setPackage(packageName))
                return START_NOT_STICKY
            }
            ACTION_START -> {
                host = intent.getStringExtra(EXTRA_HOST)?.trim().orEmpty()
                port = intent.getIntExtra(EXTRA_PORT, 5027)
                imei = intent.getStringExtra(EXTRA_IMEI)?.trim().orEmpty()
                if (imei.length !in 14..20 || host.isEmpty()) {
                    stopSelf()
                    return START_NOT_STICKY
                }
                startForeground(NOTIFICATION_ID, buildNotification(getString(R.string.notif_waiting_fix)))
                stopLoop()
                loopJob = scope.launch {
                    while (isActive) {
                        val loc = fetchBestLocation()
                        if (loc == null) {
                            updateNotif(getString(R.string.notif_no_fix))
                            broadcastStatus(getString(R.string.log_no_fix))
                            delay(INTERVAL_MS)
                            continue
                        }

                        val speedKph = speedKphFromLocation(loc)
                        val course = courseDegrees(loc, speedKph)
                        val line =
                            "GPS lat=${"%.6f".format(loc.latitude)} lon=${"%.6f".format(loc.longitude)} " +
                                "spd=${speedKph}kph course=${course}°"
                        broadcastStatus(line)
                        updateNotif(line)

                        val r = TeltonikaTcpSender.sendCodec8Record(
                            host,
                            port,
                            imei,
                            loc.latitude,
                            loc.longitude,
                            speedKph,
                            course,
                        )
                        when (r) {
                            is TeltonikaTcpSender.SendResult.Ok -> {
                                broadcastLog("ACK accepted=${r.serverAccepted} $line")
                                lastLat = loc.latitude
                                lastLon = loc.longitude
                            }
                            is TeltonikaTcpSender.SendResult.Err -> broadcastLog("ERROR: ${r.message} ($line)")
                        }

                        delay(INTERVAL_MS)
                    }
                }
            }
        }
        return START_STICKY
    }

    override fun onDestroy() {
        stopLoop()
        job.cancel()
        super.onDestroy()
    }

    private fun stopLoop() {
        loopJob?.cancel()
        loopJob = null
    }

    private suspend fun fetchBestLocation(): Location? {
        return try {
            val cts = CancellationTokenSource()
            val current = fused.getCurrentLocation(Priority.PRIORITY_HIGH_ACCURACY, cts.token).await()
            current ?: fused.lastLocation.await()
        } catch (_: Exception) {
            try {
                fused.lastLocation.await()
            } catch (_: Exception) {
                null
            }
        }
    }

    private fun speedKphFromLocation(loc: Location): Int {
        if (!loc.hasSpeed()) return 0
        return (loc.speed * 3.6f).roundToInt().coerceAtLeast(0)
    }

    /** Bearing from GPS when moving; otherwise bearing between this and last fix. */
    private fun courseDegrees(loc: Location, speedKph: Int): Int {
        if (loc.hasBearing() && (loc.speed > 0.5f || speedKph > 1)) {
            lastCourse = normalizeDeg(loc.bearing)
            return lastCourse
        }
        val la = lastLat
        val lo = lastLon
        if (la != null && lo != null) {
            val dist = FloatArray(1)
            Location.distanceBetween(la, lo, loc.latitude, loc.longitude, dist)
            if (dist[0] > 2f) {
                val prev = Location("p").apply {
                    latitude = la
                    longitude = lo
                }
                lastCourse = normalizeDeg(prev.bearingTo(loc))
                return lastCourse
            }
        }
        return lastCourse
    }

    private fun normalizeDeg(deg: Float): Int {
        var d = deg.toDouble() % 360.0
        if (d < 0) d += 360.0
        return d.roundToInt()
    }

    private fun createChannel() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.O) {
            val ch = NotificationChannel(
                CHANNEL_ID,
                getString(R.string.channel_name),
                NotificationManager.IMPORTANCE_LOW,
            )
            (getSystemService(NOTIFICATION_SERVICE) as NotificationManager).createNotificationChannel(ch)
        }
    }

    private fun buildNotification(content: String): Notification {
        val stopIntent = Intent(this, TelemetryForegroundService::class.java).apply { action = ACTION_STOP }
        val stopPi = PendingIntent.getService(
            this,
            1,
            stopIntent,
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT,
        )
        return NotificationCompat.Builder(this, CHANNEL_ID)
            .setContentTitle(getString(R.string.notif_streaming_title))
            .setContentText(content)
            .setSmallIcon(android.R.drawable.ic_menu_mylocation)
            .setOngoing(true)
            .addAction(android.R.drawable.ic_delete, getString(R.string.notif_stop), stopPi)
            .build()
    }

    private fun updateNotif(text: String) {
        (getSystemService(NOTIFICATION_SERVICE) as NotificationManager).notify(
            NOTIFICATION_ID,
            buildNotification(text),
        )
    }

    private fun broadcastStatus(line: String) {
        sendBroadcast(
            Intent(ACTION_STATUS).setPackage(packageName).putExtra(EXTRA_LINE, line),
        )
    }

    private fun broadcastLog(line: String) {
        sendBroadcast(
            Intent(ACTION_LOG).setPackage(packageName).putExtra(EXTRA_LINE, line),
        )
    }

    companion object {
        const val ACTION_START = "com.rocafleet.teltonikasim.action.START_TELEMETRY"
        const val ACTION_STOP = "com.rocafleet.teltonikasim.action.STOP_TELEMETRY"
        const val ACTION_STATUS = "com.rocafleet.teltonikasim.action.STATUS"
        const val ACTION_LOG = "com.rocafleet.teltonikasim.action.LOG"
        const val ACTION_STREAM_STOPPED = "com.rocafleet.teltonikasim.action.STREAM_STOPPED"

        const val EXTRA_HOST = "host"
        const val EXTRA_PORT = "port"
        const val EXTRA_IMEI = "imei"
        const val EXTRA_LINE = "line"

        private const val CHANNEL_ID = "teltonika_telemetry"
        private const val NOTIFICATION_ID = 1701
        private const val INTERVAL_MS = 10_000L
    }
}
