import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:maximal_bastion_mobile/engine/engine_bridge.dart';
import 'package:maximal_bastion_mobile/ui/bastion_app.dart';
import 'package:maximal_bastion_mobile/ui/tower_glyph.dart';

class _DragBridge extends EngineBridge {
  final actions = <String>[];
  final commands = <JsonMap>[];
  JsonMap? lastData;
  @override
  Future<dynamic> request(String action, [JsonMap? data]) async {
    actions.add(action);
    lastData = data;
    if (action == 'command' && data != null) commands.add(data);
  }
}

EngineBridge playing([EngineBridge? bridge]) => (bridge ?? EngineBridge())
  ..ready = true
  ..catalog = {
    'towers': List.generate(
      10,
      (i) => {
        'id': 'tower$i',
        'displayName': 'Tower $i',
        'role': 'Area control',
        'purchaseCost': 100 + i,
        'visual': {'shape': 'triangle', 'primary': '#2192aa'},
      },
    ),
  }
  ..state = {
    'screen': 'playing',
    'runId': 'test',
    'mutable': true,
    'currentWave': 12,
    'totalWaves': 30,
    'lives': 12,
    'credits': 12345,
    'speed': 1,
    'canStartWave': true,
    'waveButtonLabel': 'START WAVE 13',
    'availableTowers': List.generate(10, (i) => 'tower$i'),
    'tactical': {
      'tacticalSystemsEnabled': true,
      'pulsePlatesEnabled': true,
      'canBeginPulsePlatePlacement': false,
      'plateLabel': 'BUY 1 PLATE FOR 75 | FIELD 15/16',
    },
  };

void main() {
  for (final size in [const Size(320, 568), const Size(844, 390)]) {
    testWidgets(
      'Tutorial follows engine steps and keeps saves separate at $size',
      (tester) async {
        tester.view.devicePixelRatio = 1;
        tester.view.physicalSize = size;
        tester.platformDispatcher.textScaleFactorTestValue = 1.5;
        addTearDown(tester.view.resetPhysicalSize);
        addTearDown(tester.view.resetDevicePixelRatio);
        addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
        final bridge = _DragBridge();
        playing(bridge);
        addTearDown(bridge.dispose);
        bridge.catalog['towers'] = [
          {
            'id': 'needle_turret',
            'displayName': 'Needle Turret',
            'purchaseCost': 90,
          },
          {'id': 'shard_fan', 'displayName': 'Shard Fan', 'purchaseCost': 150},
        ];
        bridge.state
          ..['screen'] = 'menu'
          ..['waveButtonLabel'] = 'START WAVE'
          ..['canRestartWave'] = true
          ..['enemiesRemaining'] = 8;
        bridge.state['tactical']['canBeginPulsePlatePlacement'] = true;
        await tester.pumpWidget(
          BastionApp(bridge: bridge, surface: const SizedBox()),
        );
        final field = find.byKey(const ValueKey('battlefield-input'));

        Future<void> tap(String text) async {
          final label = find.text(text);
          await tester.ensureVisible(label);
          await tester.tap(label);
          await tester.pumpAndSettle();
        }

        Future<void> step(String name, int number) async {
          bridge.state
            ..['screen'] = 'playing'
            ..['tutorial'] = {
              'step': name,
              'number': number,
              'total': 8,
              'title': 'Protect the exit',
              'hint': 'Each Crawler that gets through costs a life. Keep the road covered.',
            };
          bridge.receive(
            jsonEncode({'type': 'state', 'protocol': 1, 'state': bridge.state}),
          );
          await tester.pumpAndSettle();
          expect(find.text('Tutorial · $number of 8'), findsOneWidget);
          expect(find.text('Forge'), findsNothing);
          expect(tester.takeException(), isNull);
        }

        await tap('Tutorial');
        expect(bridge.actions.single, 'tutorial');
        await step('ChooseNeedle', 1);
        await tester.tap(field);
        await tester.pump();
        expect(bridge.actions, ['tutorial']);
        await tester.tap(find.byTooltip('Pause'));
        await tester.pumpAndSettle();
        expect(find.text('Tutorial paused'), findsOneWidget);
        expect(find.text('Saves'), findsNothing);
        expect(find.text('Restart wave'), findsNothing);
        await tap('Resume tutorial');
        expect(bridge.lastData, {'paused': false});
        await tap('Needle Turret · 90');
        expect(bridge.lastData, {'kind': 'tower', 'towerId': 'needle_turret'});
        bridge.state['placement'] = {
          'active': true,
          'hasPlacementPreview': false,
        };
        await step('PlaceNeedle', 1);
        await tap('Place here');
        expect(bridge.actions.last, 'beginPlacement');
        await tester.tap(field);
        await tester.pump();
        expect(bridge.actions.last, 'pointer');
        expect(bridge.lastData?['commit'], isFalse);
        bridge.state['placement'] = {
          'active': true,
          'hasPlacementPreview': true,
          'failure': 'None',
          'x': 195,
          'y': 175,
        };
        await step('PlaceNeedle', 1);
        await tap('Place here');
        expect(bridge.lastData, {'x': 195, 'y': 175, 'commit': true});

        bridge.state['placement'] = {'active': false};
        for (final (phase, number, command) in [
          ('Doctrine', 2, 'ChooseDoctrine'),
          ('Specialization', 3, 'SpecializeTower'),
        ]) {
          bridge.state['selected'] = {
            'id': 1,
            'upgrades': [
              for (final id in ['a', 'b'])
                {
                  'name': 'Branch $id',
                  'summary': 'Upgrade',
                  'id': id,
                  'command': command,
                  'cost': 45,
                  'unlocked': true,
                },
            ],
          };
          await step(phase, number);
          await tap('Choose upgrade');
          await tap('Branch b');
          await tap('Confirm · 45');
          expect(bridge.commands.last['type'], command);
          expect(bridge.commands.last['entityId'], 1);
          expect(
            bridge.commands.last[number == 2
                ? 'doctrineId'
                : 'specializationId'],
            'b',
          );
        }
        await step('ChooseFan', 4);
        await tap('Shard Fan · 150');
        expect(bridge.lastData, {'kind': 'tower', 'towerId': 'shard_fan'});
        bridge.state['placement'] = {'active': true};
        await step('PlaceFan', 4);
        await tester.ensureVisible(find.byTooltip('Cancel placement'));
        await tester.tap(find.byTooltip('Cancel placement'));
        await tester.pumpAndSettle();
        expect(bridge.actions.last, 'cancel');
        bridge.state['placement'] = {'active': false};
        await step('ChoosePlate', 5);
        await tap('Pulse Plate');
        expect(bridge.lastData, {'kind': 'plate'});
        bridge.state['placement'] = {
          'active': true,
          'hasPlacementPreview': true,
          'failure': 'None',
          'x': 65,
          'y': 104,
        };
        await step('PlacePlate', 5);
        await tap('Place here');
        expect(bridge.lastData, {'x': 65, 'y': 104, 'commit': true});
        bridge.state['placement'] = {'active': false};
        await step('StartWave', 6);
        await tap('Start wave');
        expect(bridge.commands.last['type'], 'StartWave');
        await step('Approach', 6);
        await tap('1×');
        expect(bridge.commands.last, {'type': 'SetSpeed', 'speed': 2});
        await step('SelectNeedle', 7);
        await tester.tap(field);
        await tester.pump();
        expect(bridge.lastData?['commit'], isTrue);
        bridge.state['selected']['protocol'] = {
          'displayName': 'Rapid Cycle',
          'ready': true,
        };
        await step('Protocol', 7);
        await tap('Rapid Cycle · Ready');
        expect(bridge.commands.last, {'type': 'OverdriveTower', 'entityId': 1});
        await step('Defend', 8);
        expect(find.text('Enemies remaining · 8'), findsOneWidget);
        await step('Complete', 8);
        await tap('Replay tutorial');
        expect(bridge.actions.last, 'tutorial');
        await tap('New defense');
        await tap('Deploy defense');
        expect(bridge.actions.last, 'newRun');
        await tap('Main menu');
        expect(bridge.actions.last, 'menu');
        expect(tester.takeException(), isNull);
        await tester.pumpWidget(const SizedBox());
      },
    );
  }

  testWidgets('Restart wave requires a checkpoint and confirmation in pause', (
    tester,
  ) async {
    final bridge = _DragBridge();
    playing(bridge);
    await tester.pumpWidget(
      BastionApp(bridge: bridge, surface: const SizedBox()),
    );
    await tester.tap(find.byTooltip('Pause'));
    await tester.pumpAndSettle();
    expect(find.text('Defense paused'), findsOneWidget);
    expect(find.text('Restart wave'), findsNothing);

    bridge.state['canRestartWave'] = true;
    bridge.receive(
      jsonEncode({'type': 'state', 'protocol': 1, 'state': bridge.state}),
    );
    await tester.pump();
    await tester.tap(find.text('Restart wave'));
    await tester.pumpAndSettle();
    expect(find.text('Restart wave 12?'), findsOneWidget);
    await tester.tap(find.text('Cancel'));
    await tester.pumpAndSettle();
    expect(bridge.actions, ['pause']);
    expect(find.text('Defense paused'), findsOneWidget);

    await tester.tap(find.text('Restart wave'));
    await tester.pumpAndSettle();
    await tester.tap(find.widgetWithText(FilledButton, 'Restart wave'));
    await tester.pumpAndSettle();
    expect(bridge.actions, ['pause', 'restartWave']);
    expect(find.text('Defense paused'), findsNothing);
    expect(tester.takeException(), isNull);
  });

  testWidgets('Retry wave is offered only with a matching checkpoint', (
    tester,
  ) async {
    final bridge = _DragBridge();
    playing(bridge);
    bridge.state['screen'] = 'defeat';
    await tester.pumpWidget(
      BastionApp(
        bridge: bridge,
        surface: const ColoredBox(color: navy),
      ),
    );
    expect(find.text('Retry wave'), findsNothing);
    bridge.state['canRetryWave'] = true;
    bridge.receive(
      jsonEncode({'type': 'state', 'protocol': 1, 'state': bridge.state}),
    );
    await tester.pump();
    await tester.tap(find.text('Retry wave'));
    await tester.pump();
    expect(
      bridge.actions.where((action) => action == 'retryWave'),
      hasLength(1),
    );
  });

  for (final size in [
    const Size(320, 720),
    const Size(390, 844),
    const Size(844, 390),
  ]) {
    for (final scale in [1.0, 1.5]) {
      testWidgets('Combat and selection fit $size at text scale $scale', (
        tester,
      ) async {
        tester.view.devicePixelRatio = 1;
        tester.view.physicalSize = size;
        tester.platformDispatcher.textScaleFactorTestValue = scale;
        addTearDown(tester.view.resetPhysicalSize);
        addTearDown(tester.view.resetDevicePixelRatio);
        addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
        final bridge = playing();
        await tester.pumpWidget(
          BastionApp(
            bridge: bridge,
            surface: const ColoredBox(color: navy),
          ),
        );
        expect(tester.takeException(), isNull);
        expect(find.byTooltip('Fit whole map'), findsOneWidget);
        if (size.height > size.width || scale == 1) {
          final lastPrice = find.text('109');
          expect(lastPrice, findsOneWidget);
          expect(
            tester.getBottomRight(lastPrice).dy,
            lessThan(tester.getTopLeft(find.text('Start wave 13')).dy),
          );
        }
        expect(
          find.byTooltip('Tower 0\n100 credits · Area control'),
          findsOneWidget,
        );
        final buyPlate = find.widgetWithText(
          TextButton,
          'Buy 1 plate for 75\nField 15/16',
        );
        expect(tester.widget<TextButton>(buyPlate).onPressed, isNull);
        await tester.tap(buyPlate);
        await tester.pump();
        expect(bridge.error, isNull);
        bridge.state['isSandbox'] = true;
        bridge.state['tactical'] = {
          'tacticalSystemsEnabled': false,
          'pulsePlatesEnabled': true,
          'canBeginPulsePlatePlacement': true,
          'plateLabel': 'UNLIMITED PLATES | FIELD 0/16',
        };
        bridge.receive(
          jsonEncode({'type': 'state', 'protocol': 1, 'state': bridge.state}),
        );
        await tester.pump();
        expect(
          tester
              .widget<TextButton>(
                find.widgetWithText(TextButton, 'Unlimited plates\nField 0/16'),
              )
              .onPressed,
          isNotNull,
        );
        expect(find.text('Forge'), findsNothing);
        expect(find.text('100 credits'), findsNothing);
        expect(find.text('Lab controls'), findsOneWidget);
        expect(find.text('Test wave'), findsNothing);
        expect(tester.takeException(), isNull);
        bridge.state['placement'] = {
          'active': true,
          'kind': 'Tower',
          'towerId': 'tower0',
          'failure': 'None',
          'hasPlacementPreview': true,
          'x': 240,
          'y': 175,
        };
        bridge.receive(
          jsonEncode({'type': 'state', 'protocol': 1, 'state': bridge.state}),
        );
        await tester.pump();
        expect(tester.takeException(), isNull);
        expect(find.text('Tower 0'), findsOneWidget);
        expect(find.text('Area control'), findsOneWidget);
        expect(find.textContaining('100 credits'), findsNothing);
        expect(find.text('Position ready'), findsOneWidget);
        await tester.pumpWidget(const SizedBox());
        bridge.dispose();
      });
    }
  }
  testWidgets('A dragged tower uses the game model on a valid field preview', (
    tester,
  ) async {
    final bridge = _DragBridge();
    playing(bridge);
    addTearDown(bridge.dispose);
    await tester.pumpWidget(
      BastionApp(bridge: bridge, surface: const SizedBox()),
    );
    final catalog = tester.getCenter(
      find.byWidgetPredicate(
        (w) => w is Draggable<JsonMap> && w.data?['id'] == 'tower0',
      ),
    );
    final field =
        tester.getCenter(find.byKey(const ValueKey('battlefield-input'))) +
        const Offset(0, 44);
    final glyph = find.byWidgetPredicate(
      (w) => w is TowerGlyph && w.size == 48,
    );
    final gesture = await tester.startGesture(catalog);
    await gesture.moveBy(const Offset(0, 24));
    await tester.pump();
    expect(bridge.actions, contains('beginPlacement'));
    expect(glyph, findsOneWidget);

    void setPreview(bool valid) {
      bridge.state['placement'] = {
        'active': true,
        'towerId': 'tower0',
        'kind': 'Tower',
        'hasPlacementPreview': valid,
        'failure': valid ? 'None' : 'OutsideBuildableRegion',
      };
      bridge.receive(
        jsonEncode({'type': 'state', 'protocol': 1, 'state': bridge.state}),
      );
    }

    setPreview(false);
    await tester.pump();
    await gesture.moveTo(field);
    await tester.pump();
    expect(bridge.actions, contains('pointer'));
    expect(glyph, findsOneWidget);
    setPreview(true);
    await tester.pump();
    expect(glyph, findsNothing);
    await gesture.moveTo(catalog);
    await tester.pump();
    expect(glyph, findsOneWidget);
    await gesture.moveTo(field);
    await tester.pump();
    expect(glyph, findsNothing);
    await gesture.up();
    await tester.pump();
    expect(find.text('Place here'), findsOneWidget);
    expect(tester.takeException(), isNull);
    await tester.pumpWidget(const SizedBox());
  });

  testWidgets('Invalid build and road positions show their reason in red', (
    tester,
  ) async {
    final bridge = playing();
    addTearDown(bridge.dispose);
    await tester.pumpWidget(
      BastionApp(bridge: bridge, surface: const SizedBox()),
    );
    for (final (kind, failure, label) in [
      ('Tower', 'OutsideBuildableRegion', 'Outside build zone'),
      ('ChargeForge', 'OutsideBuildableRegion', 'Outside build zone'),
      ('PulsePlate', 'MustBeOnPath', 'Not on road'),
    ]) {
      bridge.state['placement'] = {
        'active': true,
        'kind': kind,
        if (kind == 'Tower') 'towerId': 'tower0',
        'failure': failure,
      };
      bridge.receive(
        jsonEncode({'type': 'state', 'protocol': 1, 'state': bridge.state}),
      );
      await tester.pump();
      expect(
        tester.widget<Text>(find.text(label)).style?.color,
        const Color(0xffbc2f5a),
      );
    }
    await tester.pumpWidget(const SizedBox());
  });

  testWidgets(
    'Forge shows capacity before and after purchase and previews upgrades',
    (tester) async {
      final bridge = _DragBridge();
      playing(bridge);
      addTearDown(bridge.dispose);
      bridge.catalog['tactics'] = {
        'generator': {'purchaseCost': 300},
      };
      bridge.state['tactical']['emergencyInventory'] = 1;
      bridge.state['tactical']['canUseForgeControl'] = false;
      await tester.pumpWidget(
        BastionApp(bridge: bridge, surface: const SizedBox()),
      );
      final forgeButton = find.widgetWithText(TextButton, 'Forge');
      expect(tester.widget<TextButton>(forgeButton).onPressed, isNull);

      bridge.state['tactical']['canUseForgeControl'] = true;
      bridge.state['placement'] = {
        'active': true,
        'kind': 'ChargeForge',
        'failure': 'None',
        'stats': [
          {'label': 'TIME / PLATE', 'value': '34s'},
          {'label': 'CAPACITY', 'value': '3'},
          {'label': 'PLATE DAMAGE', 'value': '+0%'},
        ],
        'description': 'Produces plates during waves.',
      };
      bridge.receive(
        jsonEncode({'type': 'state', 'protocol': 1, 'state': bridge.state}),
      );
      await tester.pump();
      expect(tester.widget<TextButton>(forgeButton).onPressed, isNotNull);
      expect(find.text('CAPACITY'), findsOneWidget);
      expect(find.text('STORAGE'), findsNothing);
      expect(find.text('+0%'), findsOneWidget);

      bridge.state['placement'] = {'active': false};
      bridge.state['generator'] = {
        'selected': true,
        'level': 1,
        'capacity': 3,
        'description': 'Produces plates during waves.',
        'stats': [
          {'label': 'TIME / PLATE', 'value': '34s'},
          {'label': 'CAPACITY', 'value': '3'},
          {'label': 'PLATE DAMAGE', 'value': '+0%'},
        ],
        'upgrade': {
          'name': 'Plate Forge · Level 2',
          'summary': 'Produces plates during waves.',
          'cost': 180,
          'unlocked': true,
          'command': 'UpgradeGenerator',
          'stats': [
            {
              'label': 'TIME / PLATE',
              'previousValue': '34s',
              'value': '26s',
              'direction': 'Increase',
            },
            {
              'label': 'CAPACITY',
              'previousValue': '3',
              'value': '4',
              'direction': 'Increase',
            },
            {
              'label': 'PLATE DAMAGE',
              'previousValue': '+0%',
              'value': '+15%',
              'direction': 'Increase',
            },
          ],
        },
      };
      bridge.receive(
        jsonEncode({'type': 'state', 'protocol': 1, 'state': bridge.state}),
      );
      await tester.pump();
      expect(find.text('3'), findsOneWidget);
      expect(find.text('26s'), findsNothing);
      final upgrade = find.text('Upgrade · 180');
      await tester.ensureVisible(upgrade);
      await tester.tap(upgrade);
      await tester.pumpAndSettle();
      expect(find.byIcon(Icons.arrow_forward), findsNWidgets(3));
      expect(find.text('4'), findsOneWidget);
      expect(find.text('26s'), findsOneWidget);
      expect(bridge.commands, isEmpty);
      final confirm = find.text('Confirm · 180');
      await tester.ensureVisible(confirm);
      await tester.tap(confirm);
      await tester.pumpAndSettle();
      expect(bridge.commands.single, {'type': 'UpgradeGenerator'});
    },
  );

  testWidgets('Menus remain scrollable with large text on a small phone', (
    tester,
  ) async {
    tester.view.devicePixelRatio = 1;
    tester.view.physicalSize = const Size(320, 568);
    tester.platformDispatcher.textScaleFactorTestValue = 1.5;
    addTearDown(tester.view.resetPhysicalSize);
    addTearDown(tester.view.resetDevicePixelRatio);
    addTearDown(tester.platformDispatcher.clearTextScaleFactorTestValue);
    final bridge = playing()..state = {'screen': 'menu'};
    await tester.pumpWidget(
      BastionApp(bridge: bridge, surface: const SizedBox()),
    );
    expect(tester.takeException(), isNull);
    expect(find.text('MAXIMAL\nBASTION'), findsOneWidget);
    await tester.ensureVisible(find.text('Settings'));
    await tester.tap(find.text('Settings'));
    await tester.pumpAndSettle();
    expect(find.text('Music'), findsOneWidget);
    expect(tester.takeException(), isNull);
    await tester.pumpWidget(const SizedBox());
    bridge.dispose();
  });

  testWidgets('Setup shows difficulty stats and mode-specific rules once', (
    tester,
  ) async {
    await tester.binding.setSurfaceSize(const Size(320, 568));
    addTearDown(() => tester.binding.setSurfaceSize(null));
    const description = 'Enemy health 100% · Enemy speed 100% · 12 lives';
    const summary =
        'ENEMY HP 100% | SPEED 100% | START CREDITS 100% | 12 LIVES | 30 WAVES';
    final bridge = playing()
      ..state = {'screen': 'menu'}
      ..catalog = {
        'challenges': [
          {
            'id': 'standard',
            'displayName': 'Standard',
            'description':
                'Full roster | Plates, Forge, Protocols, and selling enabled.',
            'rules': [],
          },
          {
            'id': 'close_quarters',
            'displayName': 'Signal Gauntlet',
            'rules': ['W2 ACCELERATE · W3 REPAIR · W4 SHIELD'],
          },
        ],
        'difficulties': [
          {
            'id': 'normal',
            'displayName': 'Medium',
            'description': description,
            'modifierSummary': summary,
          },
        ],
      };
    await tester.pumpWidget(
      BastionApp(bridge: bridge, surface: const SizedBox()),
    );
    await tester.tap(find.text('New defense'));
    await tester.pumpAndSettle();
    expect(find.text(summary), findsOneWidget);
    expect(find.text(description), findsNothing);
    expect(find.textContaining('Full roster |'), findsOneWidget);
    expect(find.text('Full tower roster'), findsNothing);
    await tester.ensureVisible(find.text('Standard'));
    await tester.tap(find.text('Standard'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Signal Gauntlet').last);
    await tester.pumpAndSettle();
    expect(find.textContaining('W2 accelerate'), findsOneWidget);
    expect(tester.takeException(), isNull);
    await tester.pumpWidget(const SizedBox());
    bridge.dispose();
  });

  for (final branch in [false, true]) {
    testWidgets('Permanent role prompt applies to branch choice: $branch', (
      tester,
    ) async {
      final bridge = playing();
      bridge.state['selected'] = {
        'id': 1,
        'displayName': 'Needle Turret',
        'upgrades': [
          if (branch) ...[
            {
              'name': 'Cycler',
              'cost': 80,
              'unlocked': true,
              'summary': 'Higher rate',
            },
            {
              'name': 'Aperture',
              'cost': 90,
              'unlocked': true,
              'summary': 'Longer range',
            },
          ] else
            {
              'id': 'apex',
              'name': 'Apex',
              'cost': 600,
              'unlocked': false,
              'summary': 'Self-activating Protocol',
            },
        ],
      };
      await tester.pumpWidget(
        BastionApp(bridge: bridge, surface: const SizedBox()),
      );
      await tester.tap(
        branch ? find.textContaining('Choose upgrade') : find.text('APEX'),
      );
      await tester.pumpAndSettle();
      expect(
        find.text('Choose an upgrade'),
        branch ? findsOneWidget : findsNothing,
      );
      expect(
        find.text('Choose a permanent role.'),
        branch ? findsOneWidget : findsNothing,
      );
      expect(find.text(branch ? 'Cycler' : 'Apex'), findsOneWidget);
      if (!branch) {
        expect(find.text('Unlocked after wave 20.'), findsOneWidget);
        final confirm = tester.widget<ButtonStyleButton>(
          find
              .ancestor(
                of: find.text('Confirm · 600'),
                matching: find.byWidgetPredicate((w) => w is ButtonStyleButton),
              )
              .first,
        );
        expect(confirm.onPressed, isNull);
      }
      expect(tester.takeException(), isNull);
      await tester.pumpWidget(const SizedBox());
      bridge.dispose();
    });
  }

  testWidgets(
    'Sandbox branch selection and confirmation omit campaign prices',
    (tester) async {
      final bridge = playing();
      bridge.state['isSandbox'] = true;
      bridge.state['selected'] = {
        'id': 1,
        'displayName': 'Needle Turret',
        'upgrades': [
          for (final name in ['Quick Feed', 'Heavy Needles'])
            {
              'name': name,
              'cost': 45,
              'unlocked': true,
              'summary': 'Test doctrine',
            },
        ],
      };
      await tester.pumpWidget(
        BastionApp(bridge: bridge, surface: const SizedBox()),
      );
      await tester.tap(find.text('Choose upgrade'));
      await tester.pumpAndSettle();
      expect(find.textContaining('45 credits'), findsNothing);
      await tester.tap(find.text('Quick Feed'));
      await tester.pumpAndSettle();
      expect(find.text('Confirm'), findsOneWidget);
      expect(find.text('Confirm · 45'), findsNothing);
      expect(tester.takeException(), isNull);
      await tester.pumpWidget(const SizedBox());
      bridge.dispose();
    },
  );

  testWidgets('Recorded towers show only earned control and support', (
    tester,
  ) async {
    final bridge = playing();
    addTearDown(bridge.dispose);
    bridge.state['screen'] = 'inspect';
    bridge.state['mutable'] = false;
    bridge.state['selected'] = {
      'id': 1,
      'displayName': 'Frost Spire',
      'progression': 'Tier 2',
      'lifetimeDamage': 40,
      'lifetimeKills': 2,
      'lifetimeControlSeconds': 0,
      'lifetimeSupportDamageEquivalent': 0,
    };
    await tester.pumpWidget(
      BastionApp(bridge: bridge, surface: const SizedBox()),
    );
    await tester.tap(find.text('Details'));
    await tester.pumpAndSettle();
    expect(find.text('Lifetime damage: 40'), findsOneWidget);
    expect(find.text('Kills: 2'), findsOneWidget);
    for (final (control, support, controlLabel, supportLabel) in [
      (0.0, 0.0, null, null),
      (0.01, 0.25, 'Control: <0.1s', 'Support contribution: <1'),
      (0.05, 0.5, 'Control: 0.1s', 'Support contribution: 1'),
      (3.25, 6.75, 'Control: 3.3s', 'Support contribution: 7'),
    ]) {
      bridge.state['selected']['lifetimeControlSeconds'] = control;
      bridge.state['selected']['lifetimeSupportDamageEquivalent'] = support;
      bridge.receive(
        jsonEncode({'type': 'state', 'protocol': 1, 'state': bridge.state}),
      );
      await tester.pump();
      if (controlLabel == null || supportLabel == null) {
        expect(find.textContaining('Control:'), findsNothing);
        expect(find.textContaining('Support contribution:'), findsNothing);
      } else {
        expect(find.text(controlLabel), findsOneWidget);
        expect(find.text(supportLabel), findsOneWidget);
      }
    }
    await tester.pumpWidget(const SizedBox());
  });

  testWidgets('Apex reference retains cost and changed multipliers', (
    tester,
  ) async {
    final bridge = playing();
    addTearDown(bridge.dispose);
    bridge.catalog['towers'] = [
      {
        'id': 'signal_beacon',
        'displayName': 'Signal Beacon',
        'role': 'Support',
        'purchaseCost': 300,
        'apex': {
          'upgradeCost': 1250,
          'damageMultiplier': 1,
          'attackSpeedMultiplier': 1.0,
          'projectileSpeedMultiplier': 1.0,
          'rangeMultiplier': 1.12,
          'utilityMultiplier': 1.18,
        },
      },
    ];
    bridge.state['paused'] = true;
    bridge.state['placement'] = {
      'active': true,
      'kind': 'Tower',
      'towerId': 'signal_beacon',
      'failure': 'None',
    };
    await tester.pumpWidget(
      BastionApp(bridge: bridge, surface: const SizedBox()),
    );
    final reference = find.text('Tower reference');
    await tester.ensureVisible(reference);
    await tester.tap(reference);
    await tester.pumpAndSettle();
    await tester.ensureVisible(find.text('utility Multiplier: 1.18'));
    expect(find.text('range Multiplier: 1.12'), findsOneWidget);
    expect(find.text('upgrade Cost: 1250'), findsOneWidget);
    expect(find.textContaining('damage Multiplier:'), findsNothing);
    expect(find.textContaining('attack Speed Multiplier:'), findsNothing);
    expect(find.textContaining('projectile Speed Multiplier:'), findsNothing);
    await tester.pumpWidget(const SizedBox());
  });

  testWidgets('Clearing Sandbox towers uses a title-only confirmation', (
    tester,
  ) async {
    await tester.binding.setSurfaceSize(const Size(320, 568));
    addTearDown(() => tester.binding.setSurfaceSize(null));
    final bridge = playing();
    bridge.state['isSandbox'] = true;
    await tester.pumpWidget(
      BastionApp(bridge: bridge, surface: const SizedBox()),
    );
    await tester.tap(find.text('Lab controls'));
    await tester.pumpAndSettle();
    await tester.ensureVisible(find.text('Clear towers'));
    await tester.tap(find.text('Clear towers'));
    await tester.pumpAndSettle();
    expect(find.text('Clear all towers?'), findsOneWidget);
    expect(
      tester.widget<AlertDialog>(find.byType(AlertDialog)).content,
      isNull,
    );
    expect(find.text('Clear'), findsOneWidget);
    expect(tester.takeException(), isNull);
    await tester.tap(find.text('Cancel'));
    await tester.pumpAndSettle();
    expect(find.byType(AlertDialog), findsNothing);
    expect(find.text('Clear towers'), findsOneWidget);
    await tester.pumpWidget(const SizedBox());
    bridge.dispose();
  });
}
