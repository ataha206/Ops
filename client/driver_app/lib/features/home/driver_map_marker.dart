import 'dart:ui' as ui;

import 'package:flutter/material.dart';
import 'package:google_maps_flutter/google_maps_flutter.dart';

/// يزداد عند تغيير رسم العلامة حتى تُعاد بناؤها رغم ثبات [devicePixelRatio].
const int kNavPuckMarkerRevision = 3;

/// علامة على شكل «puck» تنقلب مع اتجاه الحركة (heading).
Future<BitmapDescriptor> buildNavPuckMarker({
  required Color primary,
  required Color onPrimary,
  required double devicePixelRatio,
}) async {
  const logicalSize = 24.0;
  final dpr = devicePixelRatio.clamp(1.0, 4.0);
  final px = (logicalSize * dpr).round();
  final recorder = ui.PictureRecorder();
  final canvas = Canvas(
    recorder,
    Rect.fromLTWH(0, 0, px.toDouble(), px.toDouble()),
  );
  canvas.scale(dpr);

  const cx = logicalSize / 2;
  const cy = logicalSize / 2;
  const r = logicalSize * 0.38;

  final shadowPaint = Paint()
    ..color = const Color(0x45000000)
    ..maskFilter = const MaskFilter.blur(BlurStyle.normal, 2);
  canvas.drawCircle(Offset(cx, cy + 0.8), r * 1.05, shadowPaint);

  final ring = Paint()
    ..color = Colors.white
    ..style = PaintingStyle.fill;
  canvas.drawCircle(Offset(cx, cy), r + 1.4, ring);

  final fill = Paint()
    ..color = primary
    ..style = PaintingStyle.fill;
  canvas.drawCircle(Offset(cx, cy), r, fill);

  final inner = Paint()
    ..color = onPrimary.withValues(alpha: 0.92)
    ..style = PaintingStyle.fill;
  canvas.drawCircle(Offset(cx, cy), r * 0.28, inner);

  final arrow = Path()
    ..moveTo(cx, cy - r - 0.5)
    ..lineTo(cx - r * 0.42, cy - r * 0.08)
    ..lineTo(cx + r * 0.42, cy - r * 0.08)
    ..close();
  canvas.drawPath(arrow, Paint()..color = Colors.white);
  canvas.drawPath(
    arrow,
    Paint()
      ..color = primary.withValues(alpha: 0.35)
      ..style = PaintingStyle.stroke
      ..strokeWidth = 1,
  );

  final picture = recorder.endRecording();
  final image = await picture.toImage(px, px);
  final bd = await image.toByteData(format: ui.ImageByteFormat.png);
  final bytes = bd!.buffer.asUint8List();
  return BitmapDescriptor.bytes(bytes);
}
