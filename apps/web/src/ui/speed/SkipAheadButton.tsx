import { useEffect, useRef, useState } from 'preact/hooks';
import { ObraIcon } from '../icons/ObraIcon';
import { t } from '../strings';
import { SKIP_LABELS, SKIP_TARGETS } from './skipAhead';
import type { SkipAhead } from './useSkipAhead';

/**
 * The "avanzar hasta" button beside the speed buttons. It opens a short list of targets; while a
 * skip runs it is lit and a click ends the skip.
 */
export function SkipAheadButton({ skip }: { skip: SkipAhead }) {
  const [open, setOpen] = useState(false);
  const rootRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!open) {
      return undefined;
    }
    const onPointerDown = (event: PointerEvent): void => {
      if (!rootRef.current?.contains(event.target as Node)) {
        setOpen(false);
      }
    };
    window.addEventListener('pointerdown', onPointerDown);
    return () => window.removeEventListener('pointerdown', onPointerDown);
  }, [open]);

  const active = skip.active !== null;
  const label = active ? t('ui.skip.cancel') : t('ui.skip.title');
  return (
    <div class="skip-ahead" ref={rootRef}>
      <button
        type="button"
        class={active || open ? 'speed-controls__button is-active' : 'speed-controls__button'}
        aria-label={label}
        aria-expanded={open}
        title={active ? `${label}: ${t(SKIP_LABELS[skip.active ?? 'event'])}` : label}
        onClick={() => {
          if (active) {
            skip.cancel();
          } else {
            setOpen((was) => !was);
          }
        }}
      >
        <ObraIcon name="skip" class="speed-controls__icon" />
      </button>
      {open && !active && (
        <div class="skip-ahead__menu" role="menu">
          {SKIP_TARGETS.map((target) => (
            <button
              key={target}
              type="button"
              role="menuitem"
              class="skip-ahead__item"
              onClick={() => {
                setOpen(false);
                skip.start(target);
              }}
            >
              {t(SKIP_LABELS[target])}
            </button>
          ))}
        </div>
      )}
    </div>
  );
}
