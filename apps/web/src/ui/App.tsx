import type { PlayResponse, StarRating } from '@tower-magnate/shared';
import { useCallback, useEffect, useMemo, useState } from 'preact/hooks';
import { clientMessage, TOWER_LAYOUT, type Level } from '@tower-magnate/shared';
import { createCommandApi } from '../api/commandApi';
import { useSfx } from '../audio/useSfx';
import { pageTitle } from '../index';
import type { GameState } from '../model/gameState';
import { bindTowerContent } from '../model/stateContent';
import { TowerContentStore } from '../model/towerContent';
import { useStoreSelect } from '../model/useStoreSelect';
import { useGameConnection } from '../net/useGameConnection';
import type { WorkerLike } from '../net/workerSocket';
import { bindPreview, previewToolOf, worldOf } from '../render/placementSource';
import type { Stage } from '../render/stage';
import { bindUnitClicks } from '../render/unitClick';
import { bindShafts, carSourceOf } from '../render/elevatorSource';
import { bindFollowed } from '../render/followedSource';
import { bindRequesters } from '../render/requestBalloons';
import { bindEffects, bindEvents } from '../render/eventSource';
import { bindStructure, fullWidthTestTower, testTowerFromQuery } from '../render/structureSource';
import { skyPhaseAt, stepAtHour } from '../render/timeOfDay';
import {
  bindSky,
  bindWeather,
  bindUnits,
  debugStructure,
  debugUnits,
  testUnitsFromQuery,
} from '../render/unitSource';
import { isHeatOverlay, type OverlayId } from '../render/overlayColors';
import { OverlayLegend } from './overlay/OverlayLegend';
import { OverlaySelector } from './overlay/OverlaySelector';
import { overlayForKeyCode } from './overlay/overlayModel';
import { FinanceWindow } from './finance/FinanceWindow';
import { isFinanceToggleKey, isMapToggleKey, isPlainShortcut } from './keys';
import { ConnectionOverlay } from './ConnectionOverlay';
import { PlayBlocker, type PlayBlockReason } from './PlayBlocker';
import { SpeedControls } from './speed/SpeedControls';
import { useAutoPause } from './speed/useAutoPause';
import { useGameSpeed } from './speed/useGameSpeed';
import { SkipAheadButton } from './speed/SkipAheadButton';
import { useSkipAhead } from './speed/useSkipAhead';
import { useDeveloperMenu } from './developer/useDeveloperMenu';
import { BuildFeedback } from './placement/BuildFeedback';
import { bindBuildInput, type DragLabel } from './placement/bindBuildInput';
import { bindDemolishInput } from './placement/bindDemolishInput';
import { DemolishConfirm } from './placement/DemolishConfirm';
import type { Confirmation } from './placement/demolishPlan';
import { grabShaft } from './placement/buildPlan';
import { IncomeFloaters } from './income/IncomeFloaters';
import { useIncomeFloaters } from './income/useIncomeFloaters';
import { useBuildFeedback } from './placement/useBuildFeedback';
import { LevelRuler } from './LevelRuler';
import { StageHost } from './StageHost';
import { WindowLayer } from './kit';
import { RestartTowerDialogs, type RestartStep } from './menu/RestartTowerDialogs';
import { StarsWindow } from './stars/StarsWindow';
import { GoalsWindow } from './goals/GoalsWindow';
import { WeatherWindow } from './weather/WeatherWindow';
import { StatusPanel, type StatusWindowId } from './status/StatusPanel';
import { debugStarsFromQuery } from './toolbar/debugStars';
import { t } from './strings';
import { useViewportUiScale } from './uiScale';
import { Toolbar } from './toolbar/Toolbar';
import { DEFAULT_LOBBY_HEIGHT, DEFAULT_TOOL, type ToolId } from './toolbar/toolbarModel';
import { TowerMapWindow } from './TowerMapWindow';
import { MusicWindow } from './music/MusicWindow';
import { AvisosWindow } from './notices/AvisosWindow';
import { DecisionDialogs } from './notices/DecisionDialogs';
import { InfoDialogs } from './notices/InfoDialogs';
import { NewsLine } from './notices/NewsLine';
import { useNotices } from './notices/useNotices';
import { useUnreadCount } from './notices/useUnreadCount';
import { Toasts } from './toast/Toasts';
import { ElevatorWindows } from './elevator/ElevatorWindows';
import { LobbyWindows } from './lobby/LobbyWindows';
import { FollowedWindow } from './person/FollowedWindow';
import { PersonWindows } from './person/PersonWindows';
import { UnitWindows } from './unit/UnitWindows';

export interface AppProps {
  /** The play session: the token for saves and the tower to start from. */
  play: PlayResponse;
  /** Takes the tower back from another tab with a new play session. */
  onPlayHere: () => void;
  /** Shows the developer entries of the game menu. */
  developer?: boolean;
  /** Called once the Worker has saved the tower (or given up), so logging out loses nothing. */
  onLogout: () => void;
  /** A save got 401: the server no longer accepts the session. */
  onSessionLost?: () => void;
  /** Resolves true when the server started a new tower. */
  onRestartTower: () => Promise<boolean>;
  /** Tests stand in for the tower Worker. */
  createWorker?: () => WorkerLike;
}

const selectStars = (state: GameState): StarRating => state.stars;

export function App({
  play,
  onPlayHere,
  developer = false,
  onLogout,
  onSessionLost,
  onRestartTower,
  createWorker,
}: AppProps) {
  const [blocker, setBlocker] = useState<PlayBlockReason | null>(null);
  const [saveFailing, setSaveFailing] = useState(false);
  const {
    connection,
    status: connectionStatus,
    flush,
  } = useGameConnection({
    play,
    debug: developer || import.meta.env.DEV,
    onTakenOver: () => setBlocker('takenOver'),
    onOutdated: () => setBlocker('outdated'),
    onSaveFailing: setSaveFailing,
    onSessionLost: () => onSessionLost?.(),
    onFatal: () => setBlocker('error'),
    createWorker,
  });
  const connected = connectionStatus === 'live';
  const content = useMemo(() => new TowerContentStore(), []);
  useEffect(() => bindTowerContent(connection.store, content), [connection, content]);
  const [stage, setStage] = useState<Stage | null>(null);
  const uiScale = useViewportUiScale();
  const [mapOpen, setMapOpen] = useState(false);
  const [financeOpen, setFinanceOpen] = useState(false);
  const [avisosOpen, setAvisosOpen] = useState(false);
  const [starsOpen, setStarsOpen] = useState(false);
  const [weatherOpen, setWeatherOpen] = useState(false);
  const [followedOpen, setFollowedOpen] = useState(false);
  const [musicOpen, setMusicOpen] = useState(false);
  const [goalsOpen, setGoalsOpen] = useState(false);
  const [restartStep, setRestartStep] = useState<RestartStep | null>(null);
  const [overlay, setOverlay] = useState<OverlayId>('normal');
  const [tool, setTool] = useState<ToolId>(DEFAULT_TOOL);
  const [lobbyHeight, setLobbyHeight] = useState(DEFAULT_LOBBY_HEIGHT);
  // The tower's rating from the game state; 1 until the first snapshot. A dev build can force one.
  const towerStars = useStoreSelect(connection.store, selectStars);
  const stars: StarRating =
    (import.meta.env.DEV && debugStarsFromQuery(location.search)) || towerStars || 1;
  const onOpenWindow = (id: StatusWindowId): void => {
    if (id === 'map') {
      setMapOpen((open) => !open);
    }
    if (id === 'finance') {
      setFinanceOpen((open) => !open);
    }
    if (id === 'notices') {
      setAvisosOpen((open) => !open);
    }
    if (id === 'stars') {
      setStarsOpen((open) => !open);
    }
    if (id === 'weather') {
      setWeatherOpen((open) => !open);
    }
    if (id === 'followed') {
      setFollowedOpen((open) => !open);
    }
    if (id === 'music') {
      setMusicOpen((open) => !open);
    }
    if (id === 'goals') {
      setGoalsOpen((open) => !open);
    }
  };
  const { playTrigger, director } = useSfx();
  const commandApi = useMemo(() => {
    const api = createCommandApi({
      channel: connection.socket,
      onSent: (queued) => director.commandSent(queued),
    });
    connection.onMessage((message) => {
      api.receive(message);
      director.serverMessage(message);
    });
    return api;
  }, [connection, director]);
  const { floats, report } = useBuildFeedback();
  const notices = useNotices(
    connection,
    useCallback((error: string) => report({ ok: false, error }, { x: 0, y: 0 }), [report]),
  );
  const unreadNotices = useUnreadCount(notices.subscribeLine, avisosOpen);
  const openWindows = useMemo(() => {
    const open = new Set<StatusWindowId>();
    const flags: [StatusWindowId, boolean][] = [
      ['map', mapOpen],
      ['finance', financeOpen],
      ['notices', avisosOpen],
      ['stars', starsOpen],
      ['weather', weatherOpen],
      ['followed', followedOpen],
      ['music', musicOpen],
      ['goals', goalsOpen],
    ];
    for (const [id, isOpen] of flags) {
      if (isOpen) {
        open.add(id);
      }
    }
    return open;
  }, [
    mapOpen,
    financeOpen,
    avisosOpen,
    starsOpen,
    weatherOpen,
    followedOpen,
    musicOpen,
    goalsOpen,
  ]);
  const incomeFloats = useIncomeFloaters(stage, connection);
  const [pendingDemolition, setPendingDemolition] = useState<{
    confirmation: Confirmation;
    proceed: () => void;
    keepContract?: () => void;
  } | null>(null);
  const [dragLabel, setDragLabel] = useState<DragLabel | null>(null);
  const [mainLobbyHeight, setMainLobbyHeight] = useState<number | null>(null);
  const [pointerLevel, setPointerLevel] = useState<Level | null>(null);
  const onMainLobbyLevel = pointerLevel === TOWER_LAYOUT.mainLobbyFloor;
  const onUiClick = (event: MouseEvent): void => {
    if (!(event.target instanceof Element) || event.target.closest('button') === null) {
      return;
    }
    // Switching a tab and closing a window are not selections.
    if (event.target.closest('[role="tab"], .tm-window__close') !== null) {
      return;
    }
    playTrigger('ui.click');
  };

  const centerView = useCallback(
    (point: { x: number; y: number }): void => stage?.centerOn(point.x, point.y),
    [stage],
  );

  /** A notice points at a unit: bring it into view, frame it and open its panel beside it. */
  const seeUnit = (unitId: string): void => {
    stage?.centerOnUnit(unitId);
    connection.inspect.anchorUnit(unitId);
  };

  const restartTower = (): void => {
    setRestartStep(null);
    // Stop first, so this tab's last save cannot land after the reset.
    connection.socket.stop();
    void onRestartTower().then((restarted) => {
      if (!restarted) {
        setRestartStep('failed');
      }
    });
  };

  useEffect(() => {
    document.title = pageTitle();
  }, []);

  useEffect(() => {
    if (stage === null) {
      return;
    }
    // The noise and dirt overlays ask the server for a map once a game minute.
    const kind = isHeatOverlay(overlay) ? overlay : null;
    connection.commands.heat(kind);
    if (kind === null) {
      stage.showHeat(null);
      return;
    }
    return connection.onMessage((message) => {
      if (message.t === 'heat' && message.p.kind === kind) stage.showHeat(message.p);
      // A new connection starts without the request, so ask again after each snapshot.
      if (message.t === 'snapshot') connection.commands.heat(kind);
    });
  }, [stage, connection, overlay]);

  useEffect(() => {
    if (stage === null) {
      return;
    }
    const testTowerFloors = import.meta.env.DEV && testTowerFromQuery(location.search);
    if (testTowerFloors) {
      stage.showStructure(fullWidthTestTower(testTowerFloors));
      return;
    }
    const testUnitsHour = import.meta.env.DEV ? testUnitsFromQuery(location.search) : null;
    if (testUnitsHour !== null) {
      stage.showStructure(debugStructure());
      stage.showUnits(debugUnits(testUnitsHour, overlay));
      stage.showSky(skyPhaseAt(stepAtHour(testUnitsHour)));
      return;
    }
    const unbindSky = bindSky(connection.store, (phase) => stage.showSky(phase));
    const unbindWeather = bindWeather(connection.store, (condition) =>
      stage.showWeather(condition),
    );
    const unbindUnits = bindUnits(connection.store, overlay, (input) => stage.showUnits(input));
    const unbindStructure = bindStructure(connection.store, (input) => stage.showStructure(input));
    const unbindShafts = bindShafts(connection.store, (shafts, structure) =>
      stage.showShafts(shafts, structure),
    );
    const unbindFollowed = bindFollowed(connection.store, (followed) =>
      stage.showFollowed(followed),
    );
    const unbindRequesters = bindRequesters(connection.store, (ids) => stage.showRequesters(ids));
    const unbindEvents = bindEvents(connection.store, (input) => stage.showEvents(input));
    const unbindEffects = bindEffects(connection.onMessage, (effect) => stage.playEffect(effect));
    stage.feedCars(carSourceOf(connection.store));
    return () => {
      unbindFollowed();
      unbindRequesters();
      unbindEvents();
      unbindEffects();
      unbindSky();
      unbindWeather();
      unbindUnits();
      unbindStructure();
      unbindShafts();
      stage.feedCars(null);
    };
  }, [stage, connection, overlay]);

  useEffect(() => {
    if (stage === null) {
      return;
    }
    connection.viewport.cameraChanged(stage.camera());
    return stage.onCameraChange((camera) => connection.viewport.cameraChanged(camera));
  }, [stage, connection]);

  useEffect(() => {
    if (stage === null) {
      return;
    }
    if (tool === 'bulldozer') {
      return;
    }
    return bindPreview(stage, connection.store, previewToolOf(tool));
  }, [stage, connection, tool]);

  useEffect(() => {
    if (stage === null || tool !== 'inspect') {
      return;
    }
    const unbind = bindUnitClicks(stage, connection.store, {
      person: (personId) => connection.inspect.anchorPerson(personId),
      unit: (unitId) => connection.inspect.anchorUnit(unitId),
      shaft: (shaftId) => connection.inspect.requestShaftWindow(shaftId),
      lobby: (lobbyId) => connection.inspect.requestLobbyWindow(lobbyId),
      clearUnit: () => connection.inspect.clearAnchor(),
    });
    return () => {
      unbind();
      connection.inspect.clearAnchor();
    };
  }, [stage, connection, tool]);

  useEffect(() => {
    if (stage === null) {
      return;
    }
    if (tool === 'bulldozer') {
      const unbindDemolish = bindDemolishInput({
        stage,
        api: commandApi,
        world: () => {
          const state = connection.store.current?.latest;
          return state === undefined
            ? null
            : {
                structure: state.structure,
                units: state.units.values(),
                transports: state.transports.values(),
                shafts: state.shafts.values(),
                cars: state.cars.values(),
              };
        },
        watchWorld: (listener) =>
          connection.store.select(
            (state) => ({
              structure: state.structure,
              units: state.units,
              transports: state.transports,
              shafts: state.shafts,
            }),
            listener,
          ),
        confirm: (confirmation, proceed, keepContract) =>
          setPendingDemolition({ confirmation, proceed, keepContract }),
        onOutcome: (outcome, _command, at) => report(outcome, at),
      });
      return () => {
        unbindDemolish();
        setPendingDemolition(null);
      };
    }
    const unbind = bindBuildInput({
      stage,
      api: commandApi,
      tool,
      lobbyHeight,
      lobbyHeightAt: (level) =>
        level === TOWER_LAYOUT.mainLobbyFloor
          ? (connection.store.current?.latest.mainLobbyHeight ?? null)
          : null,
      shaftAt: (cell) => grabShaft(connection.store.current?.latest.shafts.values(), cell),
      worldAt: () => {
        const state = connection.store.current?.latest;
        return state === undefined ? null : worldOf(state);
      },
      onDragLabel: setDragLabel,
      onCancelTool: () => setTool(DEFAULT_TOOL),
      onOutcome: (outcome, _command, at) => report(outcome, at),
    });
    return () => {
      unbind();
    };
  }, [stage, connection, commandApi, tool, lobbyHeight, report]);

  useEffect(() => {
    if (stage === null) {
      return;
    }
    const stopHover = stage.onHoverLevel((level) => {
      if (level !== null) {
        setPointerLevel(level);
      }
    });
    const stopHeight = connection.store.select(
      (state) => state.mainLobbyHeight,
      setMainLobbyHeight,
    );
    return () => {
      stopHover();
      stopHeight();
    };
  }, [stage, connection]);

  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent): void => {
      if (isMapToggleKey(event)) {
        setMapOpen((open) => !open);
        return;
      }
      if (isFinanceToggleKey(event)) {
        setFinanceOpen((open) => !open);
        return;
      }
      // The keys 1 to 5 alone are the game speed; with Shift, 1 to 6 pick the overlay.
      const picked =
        isPlainShortcut(event) && event.shiftKey ? overlayForKeyCode(event.code) : null;
      if (picked !== null) {
        event.preventDefault();
        setOverlay(picked);
      }
    };
    window.addEventListener('keydown', onKeyDown);
    return () => window.removeEventListener('keydown', onKeyDown);
  }, []);

  const gameSpeed = useGameSpeed(connectionStatus === 'live', (speed) =>
    connection.socket.send(clientMessage('setSpeed', { speed })),
  );
  const autoPauseItem = useAutoPause(connection, gameSpeed);
  const skipAhead = useSkipAhead(connection, gameSpeed);

  const { items: developerMenuItems, settings: developerSettings } = useDeveloperMenu(
    developer,
    connectionStatus === 'live',
    (type, payload) => connection.socket.sendDebug(type, payload),
  );

  // Logging out first would end the session before the last save could reach the server.
  const logout = (): void => {
    void flush().then(() => onLogout());
  };

  return (
    <>
      <StageHost onStage={setStage} />
      <div class="ui-layer" onClick={onUiClick}>
        {stage && <LevelRuler stage={stage} side="left" />}
        {stage && <LevelRuler stage={stage} side="right" />}
        <StatusPanel
          store={connection.store}
          onOpenWindow={onOpenWindow}
          openWindows={openWindows}
          unreadNotices={unreadNotices}
          overlaySlot={<OverlaySelector overlay={overlay} onSelect={setOverlay} />}
          onLogout={logout}
          infiniteMoney={developer && developerSettings.infiniteMoney}
          belowClock={<SpeedControls {...gameSpeed} extra={<SkipAheadButton skip={skipAhead} />} />}
          saveFailing={saveFailing}
          extraMenuItems={[
            {
              id: 'newTower',
              label: t('ui.newTower'),
              separated: true,
              onSelect: () => setRestartStep('first'),
            },
            autoPauseItem,
            ...developerMenuItems,
          ]}
        />
        <OverlayLegend overlay={overlay} />
        <Toolbar
          stars={stars}
          currentTool={tool}
          onSelectTool={setTool}
          lobbyHeight={lobbyHeight}
          onLobbyHeightChange={setLobbyHeight}
          lockedLobbyHeight={onMainLobbyLevel ? (mainLobbyHeight ?? undefined) : undefined}
          showMainLobbyWarning={onMainLobbyLevel && mainLobbyHeight === null}
          disabled={!connected}
          onZoom={(direction) => stage?.zoomStep(direction)}
        />
        <BuildFeedback floats={floats} dragLabel={dragLabel} />
        <IncomeFloaters floaters={incomeFloats} />
        <ConnectionOverlay status={connectionStatus} />
        {blocker !== null && <PlayBlocker reason={blocker} onPlayHere={onPlayHere} />}
        <Toasts commands={connection.commands} />
        <NewsLine
          subscribe={notices.subscribeLine}
          onOpenAvisos={() => setAvisosOpen(true)}
          onSeeUnit={seeUnit}
        />
        <WindowLayer class="ui-windows" uiScale={uiScale}>
          {mapOpen && stage && (
            <TowerMapWindow content={content} stage={stage} onClose={() => setMapOpen(false)} />
          )}
          <DemolishConfirm
            confirmation={pendingDemolition?.confirmation ?? null}
            onConfirm={() => {
              pendingDemolition?.proceed();
              setPendingDemolition(null);
            }}
            onKeepContract={
              pendingDemolition?.keepContract === undefined
                ? undefined
                : () => {
                    pendingDemolition.keepContract?.();
                    setPendingDemolition(null);
                  }
            }
            onCancel={() => setPendingDemolition(null)}
          />
          {musicOpen && <MusicWindow onClose={() => setMusicOpen(false)} />}
          {financeOpen && (
            <FinanceWindow
              store={connection.store}
              commands={connection.commands}
              onClose={() => setFinanceOpen(false)}
            />
          )}
          {avisosOpen && (
            <AvisosWindow
              notices={notices.avisos}
              onSeeUnit={seeUnit}
              onClose={() => setAvisosOpen(false)}
            />
          )}
          {goalsOpen && (
            <GoalsWindow store={connection.store} onClose={() => setGoalsOpen(false)} />
          )}
          {starsOpen && (
            <StarsWindow store={connection.store} onClose={() => setStarsOpen(false)} />
          )}
          {weatherOpen && (
            <WeatherWindow store={connection.store} onClose={() => setWeatherOpen(false)} />
          )}
          {followedOpen && (
            <FollowedWindow
              connection={connection}
              onCenter={centerView}
              onClose={() => setFollowedOpen(false)}
            />
          )}
          <UnitWindows connection={connection} stage={stage} />
          <PersonWindows connection={connection} onCenter={centerView} stage={stage} />
          <InfoDialogs
            subscribe={connection.onMessage}
            onAcceptStars={() => void connection.commands.acceptStars()}
          />
          <DecisionDialogs
            store={connection.store}
            onAnswer={notices.answerEvent}
            closedIds={notices.closedIds}
          />
          <ElevatorWindows connection={connection} />
          <LobbyWindows connection={connection} />
          <RestartTowerDialogs
            step={restartStep}
            onStep={setRestartStep}
            onRestart={restartTower}
          />
        </WindowLayer>
      </div>
    </>
  );
}
