import { useEffect, useRef, useState } from 'preact/hooks';
import type { UnitView } from '@tower-magnate/shared';
import type { PersonInspect } from '../../model/inspectStore';
import type { GameConnection } from '../../net/gameConnection';
import { personWorldPoint } from '../../render/personPoint';
import { Button, PromptDialog, Tooltip, Window, dialogRequest, useWindowManager } from '../kit';
import { ObraIcon } from '../icons/ObraIcon';
import { personPanelId, personWindowId } from '../inspectTarget';
import { PersonPortrait, VehiclePortrait } from './PersonPortrait';
import { personBio } from './personBio';
import { t } from '../strings';
import { NAME_MAX_LENGTH } from '../unit/unitWindowModel';
import {
  followStar,
  homeRow,
  kindName,
  personTitle,
  stressBar,
  stressReasons,
  type StressBar,
  type StressReasons,
} from './personWindowModel';
import './person.css';

type Found = Extract<PersonInspect, { status: 'ok' }>;

export interface PersonWindowProps {
  personId: string;
  connection: Pick<GameConnection, 'store' | 'inspect' | 'commands'>;
  /** Moves the view to a world point, keeping the zoom. */
  onCenter: (point: { x: number; y: number }) => void;
  /** The fixed panel next to the selected person: no dragging. The close button or a click elsewhere closes it. */
  anchored?: boolean;
}

interface Place {
  x: number;
  level: number;
}

interface TowerFacts {
  units: ReadonlyMap<string, UnitView>;
  followedCount: number;
  isFollowed: boolean;
  place: Place | undefined;
}

const NO_UNITS: ReadonlyMap<string, UnitView> = new Map();

function readFacts(connection: PersonWindowProps['connection'], personId: string): TowerFacts {
  const latest = connection.store.current?.latest;
  if (latest === undefined) {
    return { units: NO_UNITS, followedCount: 0, isFollowed: false, place: undefined };
  }
  const followed = latest.followed.find((person) => person.id === personId);
  return {
    units: latest.units,
    followedCount: latest.followed.length,
    isFollowed: followed !== undefined,
    place: followed ?? latest.people.get(personId),
  };
}

function samePlace(a: Place | undefined, b: Place | undefined): boolean {
  return a === b || (a !== undefined && b !== undefined && a.x === b.x && a.level === b.level);
}

function useTowerFacts(connection: PersonWindowProps['connection'], personId: string): TowerFacts {
  const [facts, setFacts] = useState(() => readFacts(connection, personId));
  useEffect(() => {
    setFacts(readFacts(connection, personId));
    return connection.store.subscribe(() => {
      const next = readFacts(connection, personId);
      setFacts((current) =>
        current.units === next.units &&
        current.followedCount === next.followedCount &&
        current.isFollowed === next.isFollowed &&
        samePlace(current.place, next.place)
          ? current
          : next,
      );
    });
  }, [connection, personId]);
  return facts;
}

function usePersonInspect(connection: PersonWindowProps['connection'], personId: string) {
  const { inspect } = connection;
  const [data, setData] = useState(() => inspect.person(personId));
  useEffect(() => {
    setData(inspect.person(personId));
    return inspect.subscribe(() => setData(inspect.person(personId)));
  }, [inspect, personId]);
  return data;
}

/** Keeps the last value that was not undefined. */
function useLastKnown<T>(value: T | undefined): T | undefined {
  const last = useRef<T | undefined>(undefined);
  if (value !== undefined) {
    last.current = value;
  }
  return last.current;
}

/** Person window, ui.md 6.3. */
export function PersonWindow({
  personId,
  connection,
  onCenter,
  anchored = false,
}: PersonWindowProps) {
  const manager = useWindowManager();
  const { commands } = connection;
  const facts = useTowerFacts(connection, personId);
  const data = usePersonInspect(connection, personId);
  const found: Found | undefined = data?.status === 'ok' ? data : undefined;
  const currentStep = connection.store.current?.latest.step ?? 0;
  const known = useLastKnown(found);
  const place = useLastKnown(facts.place);
  const gone = data?.status === 'gone';
  const windowId = anchored ? personPanelId(personId) : personWindowId(personId);

  const storedName = known?.name ?? null;
  const renameDialogId = `renamePerson:${personId}`;
  /** An empty name clears the custom one, so the title goes back to the kind. */
  const confirmRename = (value: string): void => {
    manager.close(renameDialogId);
    const name = value.trim();
    if (name !== (storedName ?? '')) {
      void commands.renamePerson(personId, name);
    }
  };

  const close = (): void => {
    if (anchored) {
      connection.inspect.clearAnchor();
      return;
    }
    connection.inspect.forgetPerson(personId);
    manager.close(windowId);
  };

  const unitOf = (unitId: string): UnitView | undefined => facts.units.get(unitId);
  const follow = followStar(storedName !== null, facts.isFollowed, facts.followedCount, gone);
  const toggleFollow = (): void => {
    void (facts.isFollowed ? commands.unfollowPerson(personId) : commands.followPerson(personId));
  };
  const title = known === undefined ? '' : personTitle(known.personKind, known.name);
  const home = found === undefined ? null : homeRow(found.personKind, found.homeUnitId, unitOf);
  const stress = found === undefined ? null : stressBar(found.stressScore);
  // The space takes a new look each time a vehicle parks, so its look is this person's vehicle.
  const parkedIn = found?.parkedIn;
  const vehicleLook =
    parkedIn === undefined
      ? undefined
      : connection.store.current?.latest?.units.get(parkedIn)?.look;
  const reasons =
    found === undefined ? null : stressReasons(found.stressCauses, found.parkedIn !== undefined);

  const starButton = (
    <button
      type="button"
      class={`tm-person__star${follow.active ? ' is-active' : ''}`}
      aria-label={follow.label}
      aria-pressed={follow.active}
      disabled={follow.disabled}
      onClick={toggleFollow}
    >
      <svg viewBox="0 0 24 24" aria-hidden="true" focusable="false">
        <path d="M12 3l2.7 5.6 6.1.9-4.4 4.3 1 6.1L12 17l-5.4 2.9 1-6.1L3.2 9.5l6.1-.9z" />
      </svg>
    </button>
  );

  return (
    <>
      <Window
        id={windowId}
        title={title}
        onClose={close}
        draggable={!anchored}
        width={200}
        titleAction={
          known === undefined || gone ? undefined : (
            <button
              type="button"
              class="tm-window__title-action"
              aria-label={t('window.unit.rename')}
              title={t('window.unit.rename')}
              onClick={() => manager.open(dialogRequest(renameDialogId))}
            >
              <ObraIcon name="pencil" />
            </button>
          )
        }
      >
        {gone && <p class="tm-person__gone">{t('ui.goneFromTower')}</p>}
        <div class="tm-person__header">
          {known !== undefined && <PersonPortrait id={personId} kind={known.personKind} />}
          {vehicleLook !== undefined && <VehiclePortrait look={vehicleLook} />}
          {follow.reason === undefined ? (
            starButton
          ) : (
            <Tooltip text={follow.reason}>{starButton}</Tooltip>
          )}
        </div>
        {found !== undefined && stress !== null && (
          <>
            <StressMeter bar={stress} score={found.stressScore} />
            {reasons !== null && <ReasonLists reasons={reasons} />}
            {home !== null && (
              <dl class="tm-person__rows">
                <Row label={home.label} value={home.value} />
              </dl>
            )}
            <section class="tm-person__bio">
              <h3>{t('window.person.bio')}</h3>
              {personBio({
                id: personId,
                kind: found.personKind,
                sinceStep: found.sinceStep ?? null,
                tripsToday: found.tripsToday ?? 0,
                step: currentStep,
              }).lines.map((line) => (
                <p key={line}>{line}</p>
              ))}
            </section>
          </>
        )}
        <div class="tm-person__buttons">
          <Button
            disabled={gone || place === undefined}
            onClick={() => place !== undefined && onCenter(personWorldPoint(place))}
          >
            {t('ui.center')}
          </Button>
        </div>
      </Window>
      <PromptDialog
        id={renameDialogId}
        title={t('dialog.rename.title')}
        label={t('window.unit.name')}
        initialValue={storedName ?? ''}
        placeholder={known === undefined ? undefined : kindName(known.personKind)}
        maxLength={NAME_MAX_LENGTH}
        onConfirm={confirmRename}
        onCancel={() => manager.close(renameDialogId)}
      />
    </>
  );
}

/** Stress as a bar from 0 to 10, its color moving from ink to red, with the score in numbers. */
function StressMeter({ bar, score }: { bar: StressBar; score: number }) {
  return (
    <div class="tm-person__stress">
      <div class="tm-person__stress-head">
        <span>{t('window.person.stress')}</span>
        <strong>{bar.text}</strong>
      </div>
      <div
        class="tm-person__stress-bar"
        role="meter"
        aria-label={t('window.person.stress')}
        aria-valuemin={0}
        aria-valuemax={10}
        aria-valuenow={Math.round(score * 10) / 10}
        aria-valuetext={bar.text}
      >
        <span
          class="tm-person__stress-fill"
          style={{ width: `${Math.round(bar.fill * 1000) / 10}%`, background: bar.color }}
        />
      </div>
    </div>
  );
}

function ReasonLists({ reasons }: { reasons: StressReasons }) {
  if (reasons.unhappy.length === 0 && reasons.happy.length === 0) {
    return null;
  }
  return (
    <div class="tm-person__reasons">
      {reasons.unhappy.length > 0 && (
        <section class="tm-person__reason-group is-unhappy">
          <h3>{t('window.person.unhappyTitle')}</h3>
          <ul>
            {reasons.unhappy.map((reason) => (
              <li key={reason}>{reason}</li>
            ))}
          </ul>
        </section>
      )}
      {reasons.happy.length > 0 && (
        <section class="tm-person__reason-group is-happy">
          <h3>{t('window.person.happyTitle')}</h3>
          <ul>
            {reasons.happy.map((reason) => (
              <li key={reason}>{reason}</li>
            ))}
          </ul>
        </section>
      )}
    </div>
  );
}

interface RowProps {
  label: string;
  value: string;
  color?: string;
}

function Row({ label, value, color }: RowProps) {
  return (
    <div class="tm-person__row">
      <dt>{label}</dt>
      <dd style={color === undefined ? undefined : { color }}>{value}</dd>
    </div>
  );
}
