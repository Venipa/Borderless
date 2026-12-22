import type { CSSProperties } from 'react';

/** The app's dark theme tokens (Borderless.App/Styles/app.css). */
export const c = {
  accent: '#cfb0dd',
  accentText: '#000000',
  window: '#202020',
  layer: 'rgba(58, 58, 58, 0.3)',
  layerEdge: 'rgba(0, 0, 0, 0.1)',
  muted: 'rgba(255, 255, 255, 0.786)',
  faint: 'rgba(255, 255, 255, 0.545)',
  placeholder: 'rgba(255, 255, 255, 0.72)',
  icon: 'rgba(255, 255, 255, 0.9)',
  border: 'rgba(255, 255, 255, 0.084)',
  rowLine: 'rgba(255, 255, 255, 0.07)',
  subtle: 'rgba(255, 255, 255, 0.061)',
  tile: 'rgba(255, 255, 255, 0.04)',
  sweep: 'rgba(255, 255, 255, 0.07)',
  control: 'rgba(255, 255, 255, 0.061)',
  controlHover: 'rgba(255, 255, 255, 0.084)',
  controlEdge: 'rgba(255, 255, 255, 0.07)',
  buttonEdge: 'rgba(255, 255, 255, 0.094)',
  inputLine: 'rgba(255, 255, 255, 0.12)',
  inputActive: 'rgba(30, 30, 30, 0.7)',
  flyout: '#2c2c2c',
  flyoutEdge: 'rgba(117, 117, 117, 0.4)',
  tick: 'rgba(255, 255, 255, 0.36)',
} as const;

// Browsers draw Segoe UI heavier than the app does, so text is set a little lighter and titles bolder to match captures.
export const weight = { text: 350, title: 700 } as const;

export const font = '"Segoe UI Variable Text", "Segoe UI", var(--font-sans), system-ui, sans-serif';
export const display = '"Segoe UI Variable Display", "Segoe UI", var(--font-sans), system-ui, sans-serif';

/** Fluent standard button / combo fill and edges. */
export const control: CSSProperties = { backgroundColor: c.control, border: `1px solid ${c.buttonEdge}`, borderBottomColor: c.controlEdge };

/** Fluent text box at rest. */
export const textBox: CSSProperties = { backgroundColor: c.control, border: `1px solid ${c.controlEdge}`, borderBottomColor: c.inputLine };

/** Accent fill of a selected toggle button or segment. */
export const selected: CSSProperties = { backgroundColor: c.accent, border: `1px solid ${c.accent}`, color: c.accentText };

/** Thin Fluent combo chevron (app.css .aw-combobox-indicator). */
const ComboChevron = () => (
  <span aria-hidden className="h-[6px] w-[10px] shrink-0" style={{ backgroundColor: c.muted, clipPath: 'polygon(0 0, 50% 78%, 100% 0, 100% 22%, 50% 100%, 0 22%)' }} />
);

export function Combo({ value, width, height = 32 }: { value: string; width: number; height?: number }) {
  return (
    <span className="flex shrink-0 items-center justify-between rounded-md pl-3 pr-3.5 text-[14px]" style={{ ...control, width, height }}>
      {value}
      <ComboChevron />
    </span>
  );
}
