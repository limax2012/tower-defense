import 'dart:math' as math;

import 'package:flutter/material.dart';

import '../engine/engine_bridge.dart';

Color authoredColor(dynamic value, [Color fallback = const Color(0xff2192aa)]) {
  final text = value?.toString().replaceFirst('#', '') ?? '';
  final parsed = int.tryParse(text, radix: 16);
  return parsed == null ? fallback : Color(0xff000000 | parsed);
}

class TowerGlyph extends StatelessWidget {
  const TowerGlyph({super.key, required this.tower, this.size = 32});
  final JsonMap tower;
  final double size;
  @override
  Widget build(BuildContext context) => CustomPaint(
    size: Size.square(size),
    painter: _TowerPainter(tower['id']?.toString(), object(tower['visual'])),
  );
}

class _TowerPainter extends CustomPainter {
  _TowerPainter(this.id, this.visual);
  final String? id;
  final JsonMap visual;

  @override
  void paint(Canvas canvas, Size size) {
    const metal = Color(0xff839caf);
    const ink = Color(0xff0a1422);
    const light = Color(0xffe2f4fa);
    final energy = authoredColor(visual['primary']);
    final paint = Paint();
    canvas.save();
    canvas.translate(size.width / 2, size.height / 2);
    canvas.scale(size.shortestSide / 32);
    void rim(int sides, double r, Color color) {
      final points = List.generate(
        sides,
        (i) => Offset.fromDirection(2 * i * math.pi / sides - math.pi / 2, r),
      );
      canvas.drawPath(Path()..addPolygon(points, true), paint..color = color);
    }

    void line(double x, double y, double u, double v, Color c, double width) =>
        canvas.drawLine(
          Offset(x, y),
          Offset(u, v),
          paint
            ..color = c
            ..strokeWidth = width,
        );
    void disk(double radius, Color color) =>
        canvas.drawCircle(Offset.zero, radius, paint..color = color);
    rim(6, 16, const Color(0xff455e78));
    rim(6, 14.5, ink);
    switch (id) {
      case 'needle_turret':
        rim(6, 8, metal);
        rim(6, 6, ink);
        line(0, 3, 0, -14, energy, 3);
        line(0, 0, 0, -11, light, 1);
      case 'frost_spire':
        for (var i = 0; i < 6; i++) {
          line(0, -4, 0, -10, energy, 2);
          canvas.rotate(math.pi / 3);
        }
        rim(6, 6, energy);
        rim(6, 3, light);
      case 'shard_fan':
        for (final x in [-1.0, 0.0, 1.0]) {
          line(0, 4, x * 9, -10 + x.abs() * 4, energy, 3);
        }
        line(-8, 6, 8, 6, metal, 3);
      case 'watchtower':
        rim(8, 8, metal);
        rim(8, 6, ink);
        line(0, 2, 0, -15, energy, 2);
        line(-5, 2, 5, 2, energy, 2);
      case 'ember_coil':
        disk(9, energy);
        disk(6, ink);
        disk(3, energy);
        line(0, -4, 0, -12, energy, 2);
      case 'breaker_cannon':
        for (final x in [-6.0, 6.0]) {
          line(x, 6, x, -5, metal, 3);
        }
        line(0, 3, 0, -12, energy, 5);
        line(-4, -11, 4, -11, light, 2);
      case 'signal_beacon':
        rim(3, 11, energy);
        rim(3, 6, ink);
        disk(2, light);
      case 'arc_relay':
        for (var i = 0; i < 3; i++) {
          line(0, 0, 0, 9, energy, 3);
          canvas.drawCircle(const Offset(0, 9), 2.5, paint..color = light);
          canvas.rotate(math.pi * 2 / 3);
        }
      case 'siege_mortar':
        rim(8, 10, metal);
        rim(8, 8, ink);
        disk(6, energy);
        disk(3, ink);
      default:
        line(0, 0, 0, -13, energy, 2);
        rim(4, 10, energy);
        rim(4, 5, light);
    }
    canvas.restore();
  }

  @override
  bool shouldRepaint(_TowerPainter oldDelegate) =>
      oldDelegate.id != id ||
      oldDelegate.visual['primary'] != visual['primary'];
}

class StatRows extends StatelessWidget {
  const StatRows({super.key, required this.stats});
  final List<JsonMap> stats;
  @override
  Widget build(BuildContext context) => Column(
    children: stats.map((stat) {
      final previous = stat['previousValue'];
      final direction = stat['direction'];
      return Padding(
        padding: const EdgeInsets.symmetric(vertical: 5),
        child: Row(
          children: [
            Expanded(
              child: Text(
                stat['label']?.toString() ?? '',
                style: const TextStyle(color: Color(0xff5b6b80), fontSize: 13),
              ),
            ),
            Flexible(
              child: Wrap(
                alignment: WrapAlignment.end,
                crossAxisAlignment: WrapCrossAlignment.center,
                spacing: 4,
                children: [
                  if (previous != null) ...[
                    Text(
                      previous.toString(),
                      style: const TextStyle(color: Color(0xff5b6b80)),
                    ),
                    const Icon(Icons.arrow_forward, size: 14),
                  ],
                  Text(
                    '${stat['value']}',
                    textAlign: TextAlign.end,
                    style: TextStyle(
                      fontWeight: FontWeight.w600,
                      color: direction == 'Increase'
                          ? const Color(0xff127045)
                          : direction == 'Decrease'
                          ? const Color(0xffbc2f5a)
                          : null,
                    ),
                  ),
                ],
              ),
            ),
          ],
        ),
      );
    }).toList(),
  );
}
