import 'package:flutter/gestures.dart';
import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:maximal_bastion_mobile/engine/engine_bridge.dart';
import 'package:maximal_bastion_mobile/ui/bastion_app.dart';

class _RecordBridge extends EngineBridge {
  _RecordBridge(this.responses) {
    ready = true;
    state = {'screen': 'menu'};
  }

  final JsonMap responses;
  final loadedSlots = <int>[];

  @override
  Future<dynamic> request(String action, [JsonMap? data]) async {
    if (action == 'load') loadedSlots.add(data!['slot'] as int);
    return responses[action];
  }
}

Future<void> _tap(WidgetTester tester, String text) async {
  final target = find.text(text);
  await tester.ensureVisible(target);
  await tester.tap(target);
  await tester.pumpAndSettle();
}

void main() {
  const readableSaves = [
    {
      'slot': 0,
      'isOccupied': true,
      'mapId': 'foundry_loop',
      'currentWave': 3,
      'lives': 12,
    },
    {
      'slot': 2,
      'isOccupied': true,
      'mapId': 'prism_circuit',
      'currentWave': 12,
      'lives': 10,
    },
  ];
  for (final kind in [PointerDeviceKind.touch, PointerDeviceKind.mouse]) {
    testWidgets('Two ${kind.name} taps on the same save load its slot', (
      tester,
    ) async {
      final bridge = _RecordBridge({'saves': readableSaves});
      addTearDown(bridge.dispose);
      await tester.pumpWidget(
        BastionApp(bridge: bridge, surface: const SizedBox()),
      );
      await _tap(tester, 'Saves');
      await tester.tap(find.text('Autosave'), kind: kind);
      await tester.pump(const Duration(milliseconds: 80));
      await tester.tap(find.text('Save 2'), kind: kind);
      expect(bridge.loadedSlots, isEmpty);
      await tester.pump(const Duration(milliseconds: 80));
      await tester.tap(find.text('Save 2'), kind: kind);
      await tester.pumpAndSettle();
      expect(bridge.loadedSlots, [2]);

      await _tap(tester, 'Saves');
      await tester.tap(
        find.widgetWithText(TextButton, 'Load').first,
        kind: kind,
      );
      await tester.pump();
      expect(bridge.loadedSlots, [2, 0]);
    });
  }

  testWidgets('Double-tapping an in-game save confirms before loading', (
    tester,
  ) async {
    final bridge = _RecordBridge({'saves': readableSaves})
      ..state = {'screen': 'playing', 'runId': 'current', 'mutable': true};
    addTearDown(bridge.dispose);
    await tester.pumpWidget(
      BastionApp(bridge: bridge, surface: const SizedBox()),
    );
    await tester.tap(find.byTooltip('Pause'));
    await tester.pumpAndSettle();
    await _tap(tester, 'Saves');
    final autosave = find.text('Autosave');
    await tester.tap(autosave);
    await tester.pump(const Duration(milliseconds: 80));
    await tester.tap(autosave);
    await tester.pumpAndSettle();
    expect(find.text('Load this defense?'), findsOneWidget);
    expect(bridge.loadedSlots, isEmpty);
    await tester.tap(find.widgetWithText(FilledButton, 'Load'));
    await tester.pumpAndSettle();
    expect(bridge.loadedSlots, [0]);
  });

  testWidgets('Career records open the same run details as History', (
    tester,
  ) async {
    final run = {
      'runId': 'run-private-id',
      'mapId': 'internal-map',
      'mapName': 'Cinderworks',
      'challengeId': 'standard',
      'challengeName': 'Standard',
      'difficultyId': 'normal',
      'difficultyName': 'Medium',
      'currentWave': 12,
      'victory': false,
      'topTowerName': 'NONE',
      'defeatFieldRecorded': true,
      'towers': [],
      'remainingEnemies': [
        {
          'enemyId': 'internal-brute',
          'displayName': 'Brute',
          'signalRole': 'None',
        },
        {
          'enemyId': 'internal-scout',
          'displayName': 'Scout',
          'signalRole': 'Accelerator',
        },
      ],
    };
    final bridge = _RecordBridge({
      'career': {
        'runs': [run],
        'deepestRun': {
          'runId': run['runId'],
          'mapName': run['mapName'],
          'difficultyName': run['difficultyName'],
          'challengeName': run['challengeName'],
          'currentWave': 75,
        },
        'medals': [
          {'earnedCount': 2, 'isUnlocked': true},
        ],
      },
      'history': [run],
    });
    addTearDown(bridge.dispose);
    await tester.pumpWidget(
      BastionApp(bridge: bridge, surface: const SizedBox()),
    );
    await _tap(tester, 'Career');
    expect(find.text('runs · 1'), findsNothing);
    expect(
      find.text('Wave 75 · Cinderworks · Medium · Standard'),
      findsOneWidget,
    );
    await _tap(tester, 'medals · 1');
    expect(find.text('earned Count: 2'), findsOneWidget);
    expect(find.textContaining('is Unlocked'), findsNothing);
    await _tap(tester, 'Farthest wave');
    expect(find.text('Defense record'), findsOneWidget);
    expect(find.text('map Name: Cinderworks'), findsOneWidget);
    expect(find.textContaining('internal-map'), findsNothing);
    expect(find.textContaining('run-private-id'), findsNothing);
    expect(find.textContaining('defeat Field Recorded'), findsNothing);
    expect(find.text('towers · 0'), findsNothing);
    expect(find.text('display Name: Brute'), findsNothing);
    await _tap(tester, 'remaining Enemies · 2');
    expect(find.text('display Name: Brute'), findsOneWidget);
    expect(find.text('signal Role: Accelerator'), findsOneWidget);
    expect(find.text('signal Role: None'), findsNothing);
    expect(find.textContaining('internal-brute'), findsNothing);
    await tester.tap(find.byTooltip('Back'));
    await tester.pumpAndSettle();
    expect(find.text('Farthest wave'), findsOneWidget);
    await tester.tap(find.byTooltip('Back'));
    await tester.pumpAndSettle();
    await _tap(tester, 'History');
    expect(find.text('Medium · Standard'), findsOneWidget);
    await _tap(tester, 'Cinderworks · Wave 12');
    expect(find.text('map Name: Cinderworks'), findsOneWidget);
    await tester.pumpWidget(const SizedBox());
  });

  testWidgets('Empty history and unreadable saves show available actions', (
    tester,
  ) async {
    final bridge = _RecordBridge({
      'history': [],
      'saves': [
        {'slot': 1, 'isOccupied': true, 'error': 'Damaged checkpoint'},
      ],
    });
    addTearDown(bridge.dispose);
    await tester.pumpWidget(
      BastionApp(bridge: bridge, surface: const SizedBox()),
    );
    await _tap(tester, 'History');
    expect(find.text('No completed runs yet.'), findsOneWidget);
    await tester.tap(find.byTooltip('Back'));
    await tester.pumpAndSettle();
    await _tap(tester, 'Saves');
    expect(find.text('Damaged checkpoint'), findsOneWidget);
    await tester.tap(find.text('Damaged checkpoint'));
    await tester.pump(const Duration(milliseconds: 80));
    await tester.tap(find.text('Damaged checkpoint'));
    await tester.pumpAndSettle();
    expect(bridge.loadedSlots, isEmpty);
    expect(find.text('Duplicate'), findsNothing);
    expect(find.text('Delete'), findsOneWidget);
    await tester.pumpWidget(const SizedBox());
  });
}
