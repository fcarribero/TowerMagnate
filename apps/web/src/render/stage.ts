import { animationNow, gameSpeed, isAnimationPaused } from './animationClock';
import type { FireSpan, HeatData, Level, ShaftView } from '@tower-magnate/shared';
import { Application, Container, TextureSource } from 'pixi.js';
import type { DrawnFrame } from '../model/interpolation';
import 'pixi.js/unsafe-eval';
import { loadSprites } from './atlasLoader';
import { setPortraitSprites } from './personPortrait';
import {
  centerCamera,
  centerCameraOnRect,
  screenRectOf,
  type ScreenRect,
  createCamera,
  nextZoom,
  resizeCamera,
  visibleLevels,
  zoomCamera,
  type Camera,
} from './camera';
import { attachCameraInput, type CameraChange } from './cameraInput';
import { canvasSizeFromCssPixels, canvasSizeFromObservedBox, type CanvasSize } from './canvasSize';
import { cellAtCanvasPoint, type Cell } from './cellAtPoint';
import { HeatLayer } from './heatLayer';
import { GhostLayer, type Footprint, type GhostInput, type RunInput } from './ghostLayer';
import { levelAtCanvasY } from './levelRuler';
import type { Zoom } from './metrics';
import { ElevatorLayer } from './elevatorLayer';
import { EventLayer } from './eventLayer';
import type { EffectDrawing, TransientEffect } from './eventPlan';
import { PeopleLayer } from './peopleLayer';
import { SelectionMarker, type PathPoint } from './selectionMarker';
import { RequestBalloons } from './requestBalloons';
import {
  SKY_BACKGROUND,
  createSky,
  driftClouds,
  setSkyPhase,
  setSkyWeather,
  skyBackgroundAt,
  updateWeather,
} from './skyRows';
import type { WeatherCondition } from '@tower-magnate/engine/weather';
import type { SkyPhase } from './timeOfDay';
import type { SpriteRegistry } from './spriteRegistry';
import { StructureLayer } from './structureLayer';
import type { StructureInput } from './structureRows';
import { UnitLayer, type UnitsInput } from './unitLayer';

const DEFAULT_ZOOM: Zoom = 2;
const STATS_INTERVAL_MS = 500;

export interface RenderStats {
  fps: number;
  zoom: Zoom;
  floorsDrawn: number;
}

/** What the active events draw: looping sprites, the fire they hold and the people to tint. */
export interface EventsInput {
  drawings: readonly EffectDrawing[];
  fire: readonly FireSpan[];
  guests: ReadonlySet<string>;
  /** Highest built level; the helicopter and Papa Noel fly above it. */
  towerTopLevel: number;
}

export interface StageOptions {
  onStats?: (stats: RenderStats) => void;
}

export type CarSource = () => { frame: DrawnFrame; shafts: ReadonlyMap<string, ShaftView> } | null;
export type CameraListener = (camera: Camera) => void;
export type HoverLevelListener = (level: Level | null) => void;
export type HoverCellListener = (cell: Cell | null) => void;

/** A primary-button press or release on the tower, or a right click. `cell` is null off the tower. */
export interface CellInput {
  kind: 'down' | 'up' | 'cancel';
  cell: Cell | null;
  clientX: number;
  clientY: number;
  /** The pointer in world pixels at zoom 1, for hit tests finer than a tile. */
  world?: { x: number; y: number };
}
export type CellInputListener = (input: CellInput) => void;

export interface Stage {
  sprites: SpriteRegistry;
  camera(): Camera;
  /** Puts a world point (zoom 1 pixels) at the centre of the view. */
  centerOn(worldX: number, worldY: number): void;
  /** Moves the view to a drawn unit at the current zoom; false when the unit is not drawn. */
  centerOnUnit(unitId: string): boolean;
  /** The unit's rectangle in canvas device pixels, or null when it is off screen or not drawn. */
  unitScreenRect(unitId: string): ScreenRect | null;
  /** The person's rectangle in canvas device pixels, or null when they are off screen or not drawn. */
  personScreenRect(personId: string): ScreenRect | null;
  /** Marks the person with this id with an arrow that follows them as they move; null removes it. */
  showPersonSelection(personId: string | null): void;
  /** The route of the selected person, drawn as a line from their feet; empty removes it. */
  showPersonPath(path: readonly PathPoint[]): void;
  /** One zoom level in or out, keeping the centre of the view in place. */
  zoomStep(direction: 1 | -1): void;
  onCameraChange(listener: CameraListener): () => void;
  /** Called with the level under the pointer, or null when the pointer leaves the tower. */
  onHoverLevel(listener: HoverLevelListener): () => void;
  /** Called with the tile under the pointer, or null when the pointer leaves the tower. */
  onHoverCell(listener: HoverCellListener): () => void;
  /** Called for presses, releases and right clicks, for tools that build by clicking or dragging. */
  onCellInput(listener: CellInputListener): () => void;
  /** The drawn person whose body is under a world point, or null; riders in cars are not clickable. */
  personIdAt(worldX: number, worldY: number): string | null;
  /** Draws a filled run of tiles, such as a floor being dragged out; null removes it. */
  showRun(run: RunInput | null): void;
  /** Draws the placement ghost, snapped to tiles; null removes it. */
  showGhost(ghost: GhostInput | null): void;
  /** Frames a footprint, such as the unit under the pointer, or several; null removes the frames. */
  showHighlight(highlight: Footprint | readonly Footprint[] | null, color?: number): void;
  /** Marks the drawn units with these ids as selected; ids that are not drawn are skipped. */
  showSelection(unitIds: string[]): void;
  /** CSS pixels per canvas device pixel, to place DOM overlays over the canvas. */
  cssPerDevicePixel(): number;
  /** Draws the tower structure; later calls redraw only the levels that changed. */
  showStructure(input: StructureInput): void;
  /** Draws the sky of the given phase of the day behind the tower. */
  showSky(phase: SkyPhase): void;
  /** Sets the weather of the sky: sun, clouds or rain fade in and out toward it. */
  showWeather(condition: WeatherCondition): void;
  /** Draws units and transports; later calls change only what differs. */
  showUnits(input: UnitsInput): void;
  /** Draws a noise or dirt map over the tower; null removes it. */
  showHeat(data: HeatData | null): void;
  /** Marks the followed people on the floor with a lamp above the head. */
  showFollowed(followed: ReadonlySet<string>): void;
  /** Puts a speech balloon over the people who asked the tower for something. */
  showRequesters(ids: readonly string[]): void;
  /** Draws elevator shafts; later calls change only the shafts that differ. */
  showShafts(shafts: Iterable<ShaftView>, structure: ReadonlyMap<Level, string>): void;
  /**
   * Asks `source` for the cars and riders to draw on every frame. It returns
   * null while there is nothing to draw, and `shafts` says where each car runs.
   */
  feedCars(source: CarSource | null): void;
  /** Draws the flames, roaches, wedding bell and guest tint; later calls change only what differs. */
  showEvents(input: EventsInput): void;
  /** Starts a blast, the helicopter or Papa Noel, once. */
  playEffect(effect: TransientEffect): void;
  destroy(): void;
}

export async function mountStage(host: HTMLElement, options: StageOptions = {}): Promise<Stage> {
  TextureSource.defaultOptions.scaleMode = 'nearest';
  const sprites = await loadSprites();
  setPortraitSprites(sprites);

  const app = new Application();
  await app.init({
    background: SKY_BACKGROUND.day,
    antialias: false,
    resolution: 1,
    autoDensity: false,
    roundPixels: true,
    width: 1,
    height: 1,
  });
  host.appendChild(app.canvas);
  app.canvas.style.touchAction = 'none';

  const world = new Container();
  const sky = createSky();
  world.addChild(sky.view);
  const structure = new StructureLayer(sprites);
  world.addChild(structure.view);
  const units = new UnitLayer(sprites);
  const elevators = new ElevatorLayer(sprites);
  world.addChild(units.view);
  world.addChild(elevators.shaftView);
  world.addChild(units.frontView);
  // People outside the cars stand behind them; only the riders, drawn with their car, are in front.
  const people = new PeopleLayer(sprites);
  world.addChild(people.view);
  world.addChild(elevators.carView);
  const heat = new HeatLayer();
  world.addChild(heat.view);
  const events = new EventLayer(sprites);
  world.addChild(events.view);
  const ghost = new GhostLayer();
  world.addChild(ghost.view);
  const selectionMarker = new SelectionMarker();
  world.addChild(selectionMarker.view);
  const requestBalloons = new RequestBalloons();
  world.addChild(requestBalloons.view);
  app.stage.addChild(world);

  const firstSize = measureHost(host);
  const hudProbe = createHudProbe(host);
  let camera = createCamera(
    firstSize.deviceWidth,
    firstSize.deviceHeight,
    DEFAULT_ZOOM,
    hudInset(hudProbe, firstSize),
  );
  const cameraListeners = new Set<CameraListener>();
  const hoverListeners = new Set<HoverLevelListener>();
  let hoveredLevel: Level | null = null;
  const hoverCellListeners = new Set<HoverCellListener>();
  let hoveredCell: Cell | null = null;
  const cellInputListeners = new Set<CellInputListener>();
  let pointerCanvasX: number | null = null;
  let pointerCanvasY: number | null = null;

  const cssPerDevicePixel = (): number =>
    app.renderer.height === 0 ? 1 : app.canvas.clientHeight / app.renderer.height;

  const updateHoveredLevel = (): void => {
    const level = pointerCanvasY === null ? null : levelAtCanvasY(camera, pointerCanvasY);
    if (level === hoveredLevel) {
      return;
    }
    hoveredLevel = level;
    for (const listener of hoverListeners) {
      listener(level);
    }
  };

  const updateHoveredCell = (): void => {
    const cell =
      pointerCanvasX === null || pointerCanvasY === null
        ? null
        : cellAtCanvasPoint(camera, pointerCanvasX, pointerCanvasY);
    if (cell?.x === hoveredCell?.x && cell?.level === hoveredCell?.level) {
      return;
    }
    hoveredCell = cell;
    for (const listener of hoverCellListeners) {
      listener(cell);
    }
  };

  const showCamera = (): void => {
    world.scale.set(camera.zoom);
    ghost.setZoom(camera.zoom);
    world.position.set(-camera.left, -camera.top);
    const onScreen = visibleLevels(camera);
    structure.rows.showOnly(onScreen);
    units.showOnly(onScreen);
    elevators.showOnly(onScreen);
    people.showOnly(onScreen);
    events.showOnly(onScreen);
    for (const listener of cameraListeners) {
      listener(camera);
    }
    updateHoveredLevel();
    updateHoveredCell();
  };

  const applySize = (size: CanvasSize): void => {
    app.renderer.resize(size.deviceWidth, size.deviceHeight);
    app.canvas.style.width = `${size.cssWidth}px`;
    app.canvas.style.height = `${size.cssHeight}px`;
    camera = resizeCamera(
      { ...camera, bottomInset: hudInset(hudProbe, size) },
      size.deviceWidth,
      size.deviceHeight,
    );
    showCamera();
  };

  applySize(firstSize);
  const observer = observeDeviceSize(host, applySize);
  const detachInput = attachCameraInput(
    app.canvas,
    () => camera,
    (change: CameraChange) => {
      camera = change(camera);
      showCamera();
    },
  );
  const emitCellInput = (kind: CellInput['kind'], event: MouseEvent): void => {
    const canvasRect = app.canvas.getBoundingClientRect();
    const scale = cssPerDevicePixel();
    const canvasX = (event.clientX - canvasRect.left) / scale;
    const canvasY = (event.clientY - canvasRect.top) / scale;
    const cell = cellAtCanvasPoint(camera, canvasX, canvasY);
    const worldX = (camera.left + canvasX) / camera.zoom;
    const worldY = (camera.top + canvasY) / camera.zoom;
    for (const listener of cellInputListeners) {
      listener({
        kind,
        cell,
        clientX: event.clientX,
        clientY: event.clientY,
        world: { x: worldX, y: worldY },
      });
    }
  };
  const onPointerDown = (event: PointerEvent): void => {
    if (event.button === 0) {
      emitCellInput('down', event);
    }
  };
  const onPointerUp = (event: PointerEvent): void => {
    if (event.button === 0) {
      emitCellInput('up', event);
    }
  };
  const onContextMenu = (event: MouseEvent): void => {
    event.preventDefault();
    emitCellInput('cancel', event);
  };
  const onPointerMove = (event: PointerEvent): void => {
    pointerCanvasX = event.offsetX / cssPerDevicePixel();
    pointerCanvasY = event.offsetY / cssPerDevicePixel();
    updateHoveredLevel();
    updateHoveredCell();
  };
  const onPointerLeave = (): void => {
    pointerCanvasX = null;
    pointerCanvasY = null;
    updateHoveredLevel();
    updateHoveredCell();
  };
  app.canvas.addEventListener('pointermove', onPointerMove);
  app.canvas.addEventListener('pointerleave', onPointerLeave);
  app.canvas.addEventListener('pointerdown', onPointerDown);
  window.addEventListener('pointerup', onPointerUp);
  app.canvas.addEventListener('contextmenu', onContextMenu);
  let carSource: CarSource | null = null;
  let selectedPerson: string | null = null;
  const personRectOf = (personId: string) => people.rectOf(personId) ?? elevators.rectOf(personId);
  const drawPersonSelection = (): void => {
    const rect = selectedPerson === null ? null : (personRectOf(selectedPerson) ?? null);
    selectionMarker.show(rect, performance.now());
  };
  // Panels unmounted after the stage clear their selection; by then the graphics are gone.
  let destroyed = false;
  const drawCars = (): void => {
    const next = carSource?.();
    if (next) {
      elevators.showCars(next.frame, next.shafts);
      people.show(next.frame);
    }
    if (selectedPerson !== null) {
      drawPersonSelection();
    }
    requestBalloons.place(personRectOf);
  };
  app.ticker.add(drawCars);
  const drawEvents = (): void => events.tick(animationNow());
  app.ticker.add(drawEvents);
  const growBuildings = (): void => {
    structure.animate();
    if (!isAnimationPaused()) {
      driftClouds(sky, (app.ticker.deltaMS * gameSpeed()) / 1000);
      updateWeather(sky, (app.ticker.deltaMS * gameSpeed()) / 1000);
    }
  };
  app.ticker.add(growBuildings);
  const statsTimer = window.setInterval(() => {
    options.onStats?.({
      fps: Math.round(app.ticker.FPS),
      zoom: camera.zoom,
      floorsDrawn: structure.rows.drawnCount,
    });
  }, STATS_INTERVAL_MS);

  return {
    sprites,
    camera: () => camera,
    centerOn(worldX, worldY) {
      camera = centerCamera(camera, worldX, worldY);
      showCamera();
    },
    centerOnUnit(unitId) {
      const rect = units.rectOf(unitId);
      if (rect === undefined) {
        return false;
      }
      camera = centerCameraOnRect(camera, rect);
      showCamera();
      return true;
    },
    unitScreenRect(unitId) {
      const rect = units.rectOf(unitId);
      return rect === undefined ? null : screenRectOf(camera, rect);
    },
    personScreenRect(personId) {
      const rect = personRectOf(personId);
      return rect === undefined ? null : screenRectOf(camera, rect);
    },
    showPersonSelection(personId) {
      if (destroyed) return;
      if (personId !== selectedPerson) selectionMarker.setPath([]);
      selectedPerson = personId;
      drawPersonSelection();
    },
    showPersonPath(path) {
      if (destroyed) return;
      selectionMarker.setPath(path);
      drawPersonSelection();
    },
    zoomStep(direction) {
      const zoom = nextZoom(camera.zoom, direction);
      camera = zoomCamera(camera, zoom, camera.viewWidth / 2, camera.viewHeight / 2);
      showCamera();
    },
    onCameraChange(listener) {
      cameraListeners.add(listener);
      return () => cameraListeners.delete(listener);
    },
    onHoverLevel(listener) {
      hoverListeners.add(listener);
      return () => hoverListeners.delete(listener);
    },
    onHoverCell(listener) {
      hoverCellListeners.add(listener);
      return () => hoverCellListeners.delete(listener);
    },
    onCellInput(listener) {
      cellInputListeners.add(listener);
      return () => cellInputListeners.delete(listener);
    },
    personIdAt(worldX, worldY) {
      return people.idAt(worldX, worldY);
    },
    showRun(input) {
      ghost.showRun(input);
    },
    showGhost(input) {
      ghost.showGhost(input);
    },
    showHighlight(input, color) {
      ghost.showHighlight(input, color);
    },
    showSelection(unitIds) {
      if (destroyed) return;
      ghost.showSelection(
        unitIds.flatMap((id) => {
          const rect = units.rectOf(id);
          return rect === undefined ? [] : [rect];
        }),
      );
    },
    cssPerDevicePixel,
    showStructure(input) {
      structure.update(input);
    },
    showSky(phase) {
      setSkyPhase(sky, phase);
      app.renderer.background.color = skyBackgroundAt(phase);
    },
    showWeather(condition) {
      setSkyWeather(sky, condition);
    },
    showHeat(data) {
      heat.show(data);
    },
    showUnits(input) {
      const placed = [...input.units];
      const flights = [...input.transports];
      units.update({ ...input, units: placed, transports: flights });
      people.setUnits(placed);
      people.setTransports(flights);
    },
    showRequesters(ids) {
      if (destroyed) return;
      requestBalloons.setPeople(ids);
    },
    showFollowed(followed) {
      people.markFollowed(followed);
      elevators.markFollowed(followed);
    },
    showShafts(shafts, structure) {
      elevators.showShafts(shafts, structure);
    },
    feedCars(source) {
      carSource = source;
    },
    showEvents(input) {
      people.markGuests(input.guests);
      events.setTowerTop(input.towerTopLevel);
      events.showLooping(input.drawings, input.fire);
    },
    playEffect(effect) {
      events.start(effect, animationNow());
    },
    destroy() {
      destroyed = true;
      hudProbe.remove();
      app.ticker.remove(drawCars);
      app.ticker.remove(drawEvents);
      app.ticker.remove(growBuildings);
      cameraListeners.clear();
      hoverListeners.clear();
      hoverCellListeners.clear();
      cellInputListeners.clear();
      app.canvas.removeEventListener('pointerdown', onPointerDown);
      window.removeEventListener('pointerup', onPointerUp);
      app.canvas.removeEventListener('contextmenu', onContextMenu);
      app.canvas.removeEventListener('pointermove', onPointerMove);
      app.canvas.removeEventListener('pointerleave', onPointerLeave);
      window.clearInterval(statsTimer);
      detachInput();
      observer.disconnect();
      app.destroy({ removeView: true }, { children: true });
    },
  };
}

/** A hidden box as tall as the bottom HUD, so the stage can read its height in pixels. */
function createHudProbe(host: HTMLElement): HTMLElement {
  const probe = document.createElement('div');
  probe.setAttribute('aria-hidden', 'true');
  probe.style.cssText =
    'position:absolute;left:0;bottom:0;width:0;visibility:hidden;pointer-events:none;' +
    'height:calc(var(--chrome-gap, 0px) + var(--chrome-bottom-height, 0px));';
  host.appendChild(probe);
  return probe;
}

/** The bottom HUD's height in device pixels. */
function hudInset(probe: HTMLElement, size: CanvasSize): number {
  const devicePerCss = size.cssHeight === 0 ? 1 : size.deviceHeight / size.cssHeight;
  return Math.round(probe.getBoundingClientRect().height * devicePerCss);
}

function measureHost(host: HTMLElement): CanvasSize {
  return canvasSizeFromCssPixels(host.clientWidth, host.clientHeight, window.devicePixelRatio);
}

function observeDeviceSize(
  host: HTMLElement,
  onResize: (size: CanvasSize) => void,
): ResizeObserver {
  const observer = new ResizeObserver((entries) => {
    const entry = entries[0];
    if (entry === undefined) {
      return;
    }
    const cssBox = entry.contentBoxSize[0];
    if (cssBox === undefined) {
      onResize(measureHost(host));
      return;
    }
    const deviceBox = entry.devicePixelContentBoxSize?.[0];
    onResize(
      canvasSizeFromObservedBox(
        { width: cssBox.inlineSize, height: cssBox.blockSize },
        deviceBox && { width: deviceBox.inlineSize, height: deviceBox.blockSize },
        window.devicePixelRatio,
      ),
    );
  });

  try {
    observer.observe(host, { box: 'device-pixel-content-box' });
  } catch {
    observer.observe(host);
  }
  return observer;
}
