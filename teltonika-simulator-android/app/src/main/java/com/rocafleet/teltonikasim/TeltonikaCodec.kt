package com.rocafleet.teltonikasim

import java.nio.ByteBuffer
import java.nio.ByteOrder

/** Teltonika TCP: Codec 8 AVL and CRC-16/IBM (matches server `TeltonikaCrc16Ibm`). */
object TeltonikaCodec {

    fun imeiFrame(imeiDigits: String): ByteArray {
        val ascii = imeiDigits.toByteArray(Charsets.US_ASCII)
        val buf = ByteBuffer.allocate(2 + ascii.size).order(ByteOrder.BIG_ENDIAN)
        buf.putShort(ascii.size.toShort())
        buf.put(ascii)
        return buf.array()
    }

    /**
     * One GPS point, Codec 8, minimal IO (all IO counts zero).
     * @param timestampUtcMs Unix epoch milliseconds
     */
    /**
     * @param courseDegrees Track course clockwise from north, 0–359 (maps to Teltonika GPS angle field as hundredths of a degree).
     */
    fun codec8TcpPacket(
        lat: Double,
        lon: Double,
        speedKph: Int,
        timestampUtcMs: Long,
        courseDegrees: Int = 0,
    ): ByteArray {
        val record = buildCodec8Record(lat, lon, speedKph, timestampUtcMs, courseDegrees)
        val inner = ByteBuffer.allocate(1 + 1 + record.size + 1).order(ByteOrder.BIG_ENDIAN)
        inner.put(0x08) // codec 8
        inner.put(1.toByte()) // number of data 1
        inner.put(record)
        inner.put(1.toByte()) // number of data 2

        val innerBytes = inner.array()
        val crc = crc16Ibm(innerBytes)

        val full = ByteBuffer.allocate(8 + innerBytes.size + 2).order(ByteOrder.BIG_ENDIAN)
        full.putInt(0)
        full.putInt(innerBytes.size)
        full.put(innerBytes)
        full.putShort((crc and 0xFFFF).toShort())
        return full.array()
    }

    private fun buildCodec8Record(
        lat: Double,
        lon: Double,
        speedKph: Int,
        timestampUtcMs: Long,
        courseDegrees: Int,
    ): ByteArray {
        val io = byteArrayOf(
            0x00, // event IO id
            0x00, // N total IO
            0x00, // N1 1-byte elements
            0x00, // N2 count
            0x00, // N4 count
            0x00, // N8 count
        )
        val bb = ByteBuffer.allocate(8 + 1 + 15 + io.size).order(ByteOrder.BIG_ENDIAN)
        bb.putLong(timestampUtcMs)
        bb.put(0.toByte()) // priority
        bb.putInt((lon * 10_000_000.0).toInt())
        bb.putInt((lat * 10_000_000.0).toInt())
        bb.putShort(0) // altitude
        // Teltonika GPS "Angle": commonly hundredths of a degree (0–36000). Server accepts 0–360 as whole degrees too.
        val angleHundredths = courseDegrees.coerceIn(0, 359) * 100
        bb.putShort(angleHundredths.toShort())
        bb.put(7.toByte()) // satellites
        bb.putShort(speedKph.coerceAtLeast(0).toShort())
        bb.put(io)
        return bb.array()
    }

    fun crc16Ibm(data: ByteArray): Int {
        var crc = 0xFFFF
        for (b in data) {
            crc = crc xor (b.toInt() and 0xFF)
            repeat(8) {
                crc = if (crc and 1 != 0) (crc ushr 1) xor 0xA001 else (crc ushr 1)
            }
        }
        return crc and 0xFFFF
    }
}
