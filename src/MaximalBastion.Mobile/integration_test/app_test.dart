import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:integration_test/integration_test.dart';
import 'package:maximal_bastion_mobile/engine/engine_bridge.dart';
import 'package:maximal_bastion_mobile/ui/bastion_app.dart';

Future<void> until(
  WidgetTester tester,
  bool Function() condition, {
  String reason = 'engine response',
}) async {
  final deadline = DateTime.now().add(const Duration(seconds: 120));
  while (!condition() && DateTime.now().isBefore(deadline)) {
    await tester.pump(const Duration(milliseconds: 250));
  }
  expect(condition(), isTrue, reason: reason);
}

Future<void> playTutorial(WidgetTester tester, EngineBridge bridge) async {
  Future<void> step(String expected) async {
    await until(
      tester,
      () =>
          bridge.state['tutorial']?['step'] == expected || bridge.error != null,
      reason: 'Tutorial step $expected',
    );
    expect(bridge.error, isNull);
    await tester.pump();
  }

  Future<void> tap(String label) async {
    final action = find.text(label);
    await tester.ensureVisible(action);
    await tester.pump();
    await tester.tap(action);
    await tester.pump();
  }

  Future<void> field(double x, double y) async {
    final area = tester.getRect(
      find.byKey(const ValueKey('battlefield-input')),
    );
    await tester.tapAt(
      area.topLeft + Offset(x * area.width / 960, y * area.height / 720),
    );
  }

  Future<void> place(String choice, String target, double x, double y) async {
    await tap(choice);
    await step(target);
    await field(x, y);
    await until(tester, () => bridge.placement['hasPlacementPreview'] == true);
    await tester.pump();
    await tap('Place here');
  }

  await tap('Tutorial');
  await step('ChooseNeedle');
  await place('Needle Turret · 90', 'PlaceNeedle', 195, 175);
  await step('Doctrine');
  await tap('Choose upgrade');
  await tap('Quick Feed');
  await tap('Confirm · 45');
  await step('Specialization');
  await tap('Choose upgrade');
  await tap('Ricochet Array');
  await tap('Confirm · 80');
  await step('ChooseFan');
  await place('Shard Fan · 150', 'PlaceFan', 45, 195);
  await step('ChoosePlate');
  await place('Pulse Plate', 'PlacePlate', 65, 104);
  await step('StartWave');
  await tap('Start wave');
  await step('SelectNeedle');
  await field(195, 175);
  await step('Protocol');
  await tap('Rapid Cycle · Ready');
  await step('Complete');
  expect(bridge.state['currentWave'], 1);
  expect(bridge.state['lives'], 20);
  await tap('Main menu');
  await until(tester, () => bridge.screen == 'menu');
  await tester.pump();
}

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();
  testWidgets('Offline tutorial, touch placement, combat and checkpoint reload', (
    tester,
  ) async {
    final bridge = EngineBridge();
    await tester.pumpWidget(BastionApp(bridge: bridge));
    await until(
      tester,
      () => bridge.ready || bridge.fatal,
      reason: 'bundled engine startup',
    );
    expect(bridge.fatal, isFalse, reason: bridge.error);
    expect(objects(bridge.catalog['towers']).length, 10);
    expect(objects(bridge.catalog['maps']).length, 4);
    await playTutorial(tester, bridge);
    await tester.tap(find.text('New defense'));
    await tester.pump();
    await tester.ensureVisible(find.text('Deploy defense'));
    await tester.tap(find.text('Deploy defense'));
    await until(
      tester,
      () => bridge.screen == 'playing',
      reason: bridge.error ?? 'new defense',
    );
    final credits = number(bridge.state['credits']);
    final needle = objects(bridge.catalog['towers'])
        .firstWhere((tower) => tower['id'] == 'needle_turret');
    await tester.tap(
      find.byTooltip(
        '${needle['displayName']}\n${needle['purchaseCost']} credits · ${needle['role']}',
      ),
    );
    await until(tester, () => bridge.placement['active'] == true);
    final field = tester.getRect(
      find.byKey(const ValueKey('battlefield-input')),
    );
    final position =
        field.topLeft +
        Offset(field.width * 240 / 960, field.height * 175 / 720);
    await tester.tapAt(position);
    await until(tester, () => bridge.placement['hasPlacementPreview'] == true);
    expect(bridge.placement['failure'], 'None');
    await tester.ensureVisible(find.text('Place here'));
    await tester.tap(find.text('Place here'));
    await until(tester, () => number(bridge.state['credits']) < credits);
    expect(
      number(bridge.state['credits']),
      credits - number(needle['purchaseCost']),
    );
    await tester.tapAt(position);
    await until(tester, () => bridge.selected.isNotEmpty);
    expect(bridge.selected['definitionId'], 'needle_turret');
    expect(objects(bridge.selected['upgrades']).length, 2);
    final slot = await tester.runAsync(
      () => bridge.request('save', {'slot': -1}),
    );
    await tester.runAsync(() => bridge.request('cancel'));
    await tester.runAsync(
      () => bridge.request('command', {'type': 'StartWave'}),
    );
    await until(tester, () => number(bridge.state['currentWave']) == 1);
    await tester.pump(const Duration(seconds: 4));
    expect(bridge.error, isNull);
    await tester.runAsync(() => bridge.transport!.suspend(true));
    await until(tester, () => bridge.state['suspended'] == true);
    expect(bridge.state['paused'], isTrue);
    await tester.runAsync(() => bridge.transport!.suspend(false));
    bridge.ready = false;
    await tester.runAsync(() => bridge.transport!.reload());
    await until(
      tester,
      () => bridge.ready || bridge.fatal,
      reason: 'engine restart',
    );
    expect(bridge.fatal, isFalse, reason: bridge.error);
    await tester.runAsync(() => bridge.request('load', {'slot': slot}));
    await until(tester, () => bridge.screen == 'playing');
    expect(bridge.state['paused'], isTrue);
    expect(
      number(bridge.state['credits']),
      credits - number(needle['purchaseCost']),
    );
    expect(number(bridge.state['currentWave']), 0);
    expect(tester.takeException(), isNull);
    await tester.pumpWidget(const SizedBox());
    bridge.dispose();
  });
}
