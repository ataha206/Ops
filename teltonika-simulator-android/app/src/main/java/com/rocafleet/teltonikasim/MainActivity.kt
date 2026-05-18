package com.rocafleet.teltonikasim

import android.Manifest
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.content.pm.PackageManager
import android.os.Build
import android.os.Bundle
import android.widget.Button
import android.widget.TextView
import androidx.activity.result.contract.ActivityResultContracts
import androidx.appcompat.app.AppCompatActivity
import androidx.core.content.ContextCompat
import com.google.android.material.textfield.TextInputEditText

class MainActivity : AppCompatActivity() {

    private lateinit var logView: TextView
    private lateinit var statusView: TextView
    private lateinit var btnStart: Button
    private lateinit var btnStop: Button

    private val streamReceiver = object : BroadcastReceiver() {
        override fun onReceive(context: Context?, intent: Intent?) {
            when (intent?.action) {
                TelemetryForegroundService.ACTION_STATUS -> {
                    statusView.text = intent.getStringExtra(TelemetryForegroundService.EXTRA_LINE).orEmpty()
                }
                TelemetryForegroundService.ACTION_LOG -> {
                    val line = intent.getStringExtra(TelemetryForegroundService.EXTRA_LINE).orEmpty()
                    logView.append(line)
                    logView.append("\n")
                }
                TelemetryForegroundService.ACTION_STREAM_STOPPED -> {
                    setStreamingUi(false)
                }
            }
        }
    }

    private val permLauncher = registerForActivityResult(
        ActivityResultContracts.RequestMultiplePermissions(),
    ) { granted ->
        val fine = granted[Manifest.permission.ACCESS_FINE_LOCATION] == true
        if (!fine) {
            appendLog("Location permission is required for GPS.")
            return@registerForActivityResult
        }
        if (Build.VERSION.SDK_INT >= 33 && granted[Manifest.permission.POST_NOTIFICATIONS] != true) {
            appendLog("Notification permission denied — Android may limit the foreground notification.")
        }
        startTelemetryService()
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        setContentView(R.layout.activity_main)

        logView = findViewById(R.id.log)
        statusView = findViewById(R.id.status)
        btnStart = findViewById(R.id.btnStart)
        btnStop = findViewById(R.id.btnStop)
        val host = findViewById<TextInputEditText>(R.id.host)
        val port = findViewById<TextInputEditText>(R.id.port)
        val imei = findViewById<TextInputEditText>(R.id.imei)

        btnStart.setOnClickListener {
            val imeiDigits = imei.text?.toString()?.trim().orEmpty()
            if (imeiDigits.length !in 14..20) {
                appendLog("IMEI must be 14–20 digits.")
                return@setOnClickListener
            }
            requestPermsAndStart(host, port, imeiDigits)
        }

        btnStop.setOnClickListener {
            stopService(
                Intent(this, TelemetryForegroundService::class.java).apply {
                    action = TelemetryForegroundService.ACTION_STOP
                },
            )
            setStreamingUi(false)
        }
    }

    override fun onStart() {
        super.onStart()
        val filter = IntentFilter().apply {
            addAction(TelemetryForegroundService.ACTION_STATUS)
            addAction(TelemetryForegroundService.ACTION_LOG)
            addAction(TelemetryForegroundService.ACTION_STREAM_STOPPED)
        }
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            registerReceiver(streamReceiver, filter, ContextCompat.RECEIVER_NOT_EXPORTED)
        } else {
            @Suppress("DEPRECATION")
            registerReceiver(streamReceiver, filter)
        }
    }

    override fun onStop() {
        unregisterReceiver(streamReceiver)
        super.onStop()
    }

    private fun requestPermsAndStart(
        hostField: TextInputEditText,
        portField: TextInputEditText,
        imeiDigits: String,
    ) {
        pendingHost = hostField.text?.toString()?.trim().orEmpty().ifEmpty { "10.0.2.2" }
        pendingPort = portField.text?.toString()?.trim()?.toIntOrNull() ?: 5027
        pendingImei = imeiDigits

        val needs = mutableListOf<String>()
        if (ContextCompat.checkSelfPermission(this, Manifest.permission.ACCESS_FINE_LOCATION)
            != PackageManager.PERMISSION_GRANTED
        ) {
            needs.add(Manifest.permission.ACCESS_FINE_LOCATION)
        }
        if (Build.VERSION.SDK_INT >= 33 &&
            ContextCompat.checkSelfPermission(this, Manifest.permission.POST_NOTIFICATIONS)
            != PackageManager.PERMISSION_GRANTED
        ) {
            needs.add(Manifest.permission.POST_NOTIFICATIONS)
        }
        if (needs.isEmpty()) {
            startTelemetryService()
        } else {
            permLauncher.launch(needs.toTypedArray())
        }
    }

    private var pendingHost: String = ""
    private var pendingPort: Int = 5027
    private var pendingImei: String = ""

    private fun startTelemetryService() {
        val i = Intent(this, TelemetryForegroundService::class.java).apply {
            action = TelemetryForegroundService.ACTION_START
            putExtra(TelemetryForegroundService.EXTRA_HOST, pendingHost)
            putExtra(TelemetryForegroundService.EXTRA_PORT, pendingPort)
            putExtra(TelemetryForegroundService.EXTRA_IMEI, pendingImei)
        }
        ContextCompat.startForegroundService(this, i)
        setStreamingUi(true)
        appendLog("Streaming started (GPS every 10s). You can leave the app — check the notification.")
    }

    private fun setStreamingUi(running: Boolean) {
        btnStart.isEnabled = !running
        btnStop.isEnabled = running
        if (!running) {
            statusView.setText(R.string.status_idle)
        }
    }

    private fun appendLog(line: String) {
        logView.append(line)
        logView.append("\n")
    }
}
