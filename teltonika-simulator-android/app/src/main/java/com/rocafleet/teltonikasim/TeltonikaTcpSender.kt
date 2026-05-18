package com.rocafleet.teltonikasim

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.net.InetSocketAddress
import java.net.Socket

/** TCP IMEI handshake + single Codec 8 record + server ACK (matches Fleet API listener). */
object TeltonikaTcpSender {

    suspend fun sendCodec8Record(
        host: String,
        port: Int,
        imeiDigits: String,
        lat: Double,
        lon: Double,
        speedKph: Int,
        courseDegrees: Int,
        timestampUtcMs: Long = System.currentTimeMillis(),
    ): SendResult = withContext(Dispatchers.IO) {
        if (imeiDigits.length !in 14..20) {
            return@withContext SendResult.Err("IMEI must be 14–20 digits")
        }
        try {
            Socket().use { socket ->
                socket.tcpNoDelay = true
                socket.connect(InetSocketAddress(host, port), 15_000)
                val out = socket.getOutputStream()
                val input = socket.getInputStream()

                out.write(TeltonikaCodec.imeiFrame(imeiDigits))
                out.flush()

                val ack = ByteArray(1)
                val n = input.read(ack)
                if (n != 1 || ack[0] != 0x01.toByte()) {
                    return@withContext SendResult.Err("IMEI ack failed")
                }

                val pkt = TeltonikaCodec.codec8TcpPacket(
                    lat,
                    lon,
                    speedKph,
                    timestampUtcMs,
                    courseDegrees,
                )
                out.write(pkt)
                out.flush()

                val ackRecords = ByteArray(4)
                val nr = input.read(ackRecords)
                val accepted = if (nr == 4) {
                    java.nio.ByteBuffer.wrap(ackRecords).order(java.nio.ByteOrder.BIG_ENDIAN).int
                } else {
                    -1
                }
                SendResult.Ok(accepted)
            }
        } catch (e: Exception) {
            SendResult.Err(e.message ?: "send failed")
        }
    }

    sealed class SendResult {
        data class Ok(val serverAccepted: Int) : SendResult()
        data class Err(val message: String) : SendResult()
    }
}
