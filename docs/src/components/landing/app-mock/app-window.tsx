import type { ReactNode, Ref } from 'react';
import { appName } from '@/lib/shared';
import { assetUrl } from '@/lib/site';
import { FluentIcon, type FluentIconName } from './fluent-icons';
import { GamesPage, type GamesPageProps } from './games-page';
import { c, Combo, control, display, font, selected, weight } from './theme';
import { ToggleSwitch } from './toggle-switch';
import { useTween } from './use-tween';

/** The app window's design size; the scene scales it down. */
export const APP_SIZE = 800;

export type AudioMode = 'off' | 'mute' | 'custom';

export interface RulePageProps {
  /** The picked game's executable and window title. */
  game: { exe: string; title: string };
  borderless: boolean;
  expand: boolean;
  lockCursor: boolean;
  audio: AudioMode;
  /** In background level in percent (0-100), shown while audio is custom. */
  volume: number;
  /** In front level; with frontLive it is the game's own level (no stored value) and gets the accent dot. */
  frontVolume: number;
  frontLive: boolean;
  /** Typed into the program field while the picker is open. */
  query: string;
  pickerOpen: boolean;
  picked: boolean;
  borderlessRef: Ref<HTMLSpanElement>;
  expandRef: Ref<HTMLSpanElement>;
  fieldRef: Ref<HTMLDivElement>;
  pickRef: Ref<HTMLDivElement>;
  lockRef: Ref<HTMLSpanElement>;
  customRef: Ref<HTMLSpanElement>;
  /** Slider track; the cursor aims at the thumb along it. */
  trackRef: Ref<HTMLSpanElement>;
}

const processes = [
  { exe: 'chrome.exe', title: 'New Tab - Google Chrome' },
  { exe: 'Discord.exe', title: '#general - Discord' },
  { exe: 'eldenring.exe', title: 'ELDEN RING™' },
  { exe: 'Aion2.exe', title: 'AION2' }, // mock name
  { exe: 'steam.exe', title: 'Steam' },
  { exe: 'Spotify.exe', title: 'Spotify Premium' },
] as const;

/** Every case-insensitive match in accent, like the app's process picker. */
function Marked({ text, query }: { text: string; query: string }) {
  if (!query) return <>{text}</>;
  const parts = text.split(new RegExp(`(${query})`, 'gi'));
  return (
    <>
      {parts.map((part, i) =>
        part.toLowerCase() === query.toLowerCase() ? (
          <span key={i} style={{ color: c.accent, fontWeight: weight.title }}>
            {part}
          </span>
        ) : (
          part
        ),
      )}
    </>
  );
}

/** Program field of a new rule with its process list, as the app draws it while picking. */
function ProgramField({ game, query, pickerOpen, fieldRef, pickRef }: Pick<RulePageProps, 'game' | 'query' | 'pickerOpen' | 'fieldRef' | 'pickRef'>) {
  const matches = processes.filter(({ exe, title }) => `${exe} ${title}`.toLowerCase().includes(query.toLowerCase()));
  return (
    <div className="relative min-w-0 flex-1">
      <div
        ref={fieldRef}
        className="flex h-[34px] items-center gap-2 rounded-md pl-[11px] pr-1 text-[14px]"
        style={{
          backgroundColor: pickerOpen ? c.inputActive : c.control,
          border: `1px solid ${c.controlEdge}`,
          borderBottom: pickerOpen ? `2px solid ${c.accent}` : `1px solid ${c.inputLine}`,
        }}
      >
        <FluentIcon name="search" style={{ color: c.muted }} />
        <span className="flex min-w-0 flex-1 items-center pl-1">
          {query}
          {pickerOpen ? <span className="ml-px h-4 w-px animate-pulse bg-white motion-reduce:animate-none" /> : null}
          {query ? null : <span style={{ color: c.placeholder }}>Pick a game or program</span>}
        </span>
        {query ? (
          <span className="grid size-7 place-items-center">
            <FluentIcon name="dismiss" size={14} />
          </span>
        ) : null}
      </div>
      {pickerOpen ? (
        <div
          className="absolute inset-x-0 top-[calc(100%+4px)] z-10 flex flex-col rounded-[10px]"
          style={{ backgroundColor: c.flyout, border: `1px solid ${c.flyoutEdge}`, boxShadow: '0 8px 16px rgba(0, 0, 0, 0.26)' }}
        >
          <div className="max-h-[234px] overflow-hidden py-0.5" style={{ borderBottom: `1px solid ${c.flyoutEdge}` }}>
            {matches.map(({ exe, title }) => (
              <div
                key={exe}
                ref={exe === game.exe ? pickRef : undefined}
                className="relative mx-1 my-0.5 flex h-12 items-center gap-2.5 rounded-md px-2.5"
                style={exe === game.exe ? { backgroundColor: c.controlHover } : undefined}
              >
                {exe === game.exe ? <span className="absolute left-0 h-4 w-[3px] rounded-sm" style={{ backgroundColor: c.accent }} /> : null}
                <FluentIcon name="app" style={{ color: c.icon }} />
                <span className="flex min-w-0 flex-col">
                  <span className="text-[14px] leading-5"><Marked text={exe} query={query} /></span>
                  <span className="truncate text-[12px] leading-4" style={{ color: c.muted }}><Marked text={title} query={query} /></span>
                </span>
              </div>
            ))}
          </div>
          <div className="m-1 flex items-center gap-2.5 px-2.5 py-2 text-[14px] leading-5">
            <FluentIcon name="folder" style={{ color: c.muted }} />
            Choose executable…
          </div>
        </div>
      ) : null}
    </div>
  );
}

/** A saved program as the app shows it: a chip that opens the match menu. */
function ProgramChip({ game, fieldRef }: Pick<RulePageProps, 'game' | 'fieldRef'>) {
  return (
    <div ref={fieldRef} className="flex h-8 min-w-0 items-center gap-2 rounded-md px-2.5" style={control}>
      <FluentIcon name="app" style={{ color: c.icon }} />
      <span className="whitespace-nowrap text-[14px]">{game.exe}</span>
      <span className="truncate text-[13px]" style={{ color: c.muted }}>· “{game.title}”</span>
      <FluentIcon name="chevronRight" size={12} className="shrink-0 rotate-90" style={{ color: c.muted }} />
    </div>
  );
}

const GroupTitle = ({ children, first }: { children: ReactNode; first?: boolean }) => (
  <h3 className={`mb-2 text-[14px] leading-5 ${first ? '' : 'mt-4'}`} style={{ fontWeight: weight.title }}>{children}</h3>
);

const Card = ({ children, className = '' }: { children: ReactNode; className?: string }) => (
  <div className={`flex flex-col rounded-xl ${className}`} style={{ border: `1px solid ${c.border}` }}>{children}</div>
);

const RowIcon = ({ name }: { name: FluentIconName }) => (
  <span className="grid size-8 shrink-0 place-items-center rounded-md" style={{ backgroundColor: c.subtle, color: c.icon }}>
    <FluentIcon name={name} />
  </span>
);

interface SwitchRowSpec {
  icon: FluentIconName;
  title: string;
  hint?: string;
  on?: boolean;
  disabled?: boolean;
  ref?: Ref<HTMLSpanElement>;
}

/** Compact switch row (SwitchOptionRow): a full-width band with a line above all but the first. */
function SwitchRow({ icon, title, hint, on = false, disabled, ref, after }: SwitchRowSpec & { after?: ReactNode }) {
  return (
    <div className="flex min-h-[52px] items-center gap-3 px-3.5 py-2.5 [&:not(:first-child)]:border-t" style={{ borderColor: c.rowLine, opacity: disabled ? 0.5 : 1 }}>
      <RowIcon name={icon} />
      <span className="flex min-w-0 flex-1 flex-col">
        <span className="text-[14px] leading-5">{title}</span>
        {hint ? <span className="mt-0.5 truncate text-[10px] leading-[13px] tracking-[0.015em]" style={{ color: c.faint }}>{hint}</span> : null}
      </span>
      {after ?? <ToggleSwitch ref={ref} on={on} />}
    </div>
  );
}

const SwitchRows = ({ rows }: { rows: SwitchRowSpec[] }) => rows.map((row) => <SwitchRow key={row.title} {...row} />);

function Segmented({ value, customRef }: { value: AudioMode; customRef: Ref<HTMLSpanElement> }) {
  const options: [AudioMode, string][] = [['off', 'Off'], ['mute', 'Mute'], ['custom', 'Custom']];
  return (
    <span className="flex">
      {options.map(([mode, name]) => (
        <span
          key={mode}
          ref={mode === 'custom' ? customRef : undefined}
          className="flex h-7 items-center px-2.5 pb-0.5 text-[13px] transition-colors duration-[83ms] first:rounded-l-md last:rounded-r-md motion-reduce:transition-none [&:not(:first-child)]:border-l-0"
          style={mode === value ? selected : control}
        >
          {name}
        </span>
      ))}
    </span>
  );
}

/** One level row of Custom audio (VolumeRow): label, speaker, slider with ticks, speaker, number box, %. Mounted only while custom, so it starts at its value. */
function VolumeRow({ label, value, live, trackRef }: { label: string; value: number; live?: boolean; trackRef?: Ref<HTMLSpanElement> }) {
  const shown = useTween(value, 900);
  return (
    <div className="mt-3 flex items-center gap-2">
      <span className="flex w-24 shrink-0 items-center gap-1.5 text-[13px]">
        {label}
        {live ? <span aria-hidden className="size-1.5 rounded-full" style={{ backgroundColor: c.accent }} /> : null}
      </span>
      <FluentIcon name="speaker1" size={14} style={{ color: c.muted }} />
      <span className="relative h-8 min-w-0 flex-1">
        <span className="absolute inset-x-0 top-1/2 h-1 -translate-y-1/2 rounded-full" style={{ backgroundColor: c.faint }} />
        <span className="absolute left-0 top-1/2 h-1 -translate-y-1/2 rounded-full" style={{ width: `calc(10px + (100% - 20px) * ${shown / 100})`, backgroundColor: c.accent }} />
        {/* Thumb travel is inset by its radius, like the app's slider; the cursor aims along this span. */}
        <span ref={trackRef} className="absolute inset-x-2.5 inset-y-0">
          {[0, 25, 50, 75, 100].map((tick) => (
            <span key={tick} className="absolute top-[calc(50%+5px)] h-1 w-px" style={{ left: `${tick}%`, backgroundColor: c.tick }} />
          ))}
          <span className="absolute top-1/2 size-5 -translate-x-1/2 -translate-y-1/2 rounded-full border-2" style={{ left: `${shown}%`, borderColor: c.accent }} />
        </span>
      </span>
      <FluentIcon name="speaker2" size={14} style={{ color: c.muted }} />
      <span className="flex h-[34px] w-[52px] items-center justify-end rounded-md pr-3 text-[14px] tabular-nums" style={control}>
        {Math.round(shown)}
      </span>
      <span className="text-[13px]" style={{ color: c.muted }}>%</span>
    </div>
  );
}

/** Minimize, maximize and close, drawn instead of Segoe Fluent Icons glyphs, which only exist on Windows. */
const captionGlyphs = [
  <path key="min" d="M0 5.5h10" />,
  <rect key="max" x="0.5" y="0.5" width="9" height="9" rx="1" fill="none" />,
  <path key="close" d="M0 0l10 10M10 0L0 10" />,
];

function TitleBar() {
  return (
    <div className="flex h-12 shrink-0 items-center pl-1">
      <span className="grid h-8 w-10 place-items-center">
        <FluentIcon name="menu" />
      </span>
      <img src={assetUrl('/logo-128.png')} alt="" width={16} height={16} className="ml-1.5 mr-2 rounded-[3px]" />
      <span className="flex-1 text-[14px]">{appName}</span>
      {captionGlyphs.map((glyph) => (
        <span key={glyph.key} className="grid h-8 w-11 place-items-center self-start">
          <svg aria-hidden width={10} height={10} stroke="currentColor">{glyph}</svg>
        </span>
      ))}
    </div>
  );
}

const navItems: FluentIconName[] = ['games', 'monitor', 'options'];

const NavItem = ({ icon, active }: { icon: FluentIconName; active?: boolean }) => (
  <span className="relative mb-1 flex h-9 items-center rounded-md px-3" style={active ? { backgroundColor: c.subtle } : undefined}>
    {active ? <span className="absolute left-0 top-2.5 h-4 w-[3px] rounded-sm" style={{ backgroundColor: c.accent }} /> : null}
    <FluentIcon name={icon} />
  </span>
);

/** Compact navigation pane: Games, Rules, Profiles, and Settings at the bottom. */
const NavPane = ({ active }: { active: FluentIconName }) => (
  <div className="flex w-12 shrink-0 flex-col p-1">
    {navItems.map((icon) => <NavItem key={icon} icon={icon} active={icon === active} />)}
    <span className="flex-1" />
    <span className="m-1 h-px" style={{ backgroundColor: c.border }} />
    <NavItem icon="settings" />
  </div>
);

const perfRows = [['Process priority', 'Above normal'], ['Power plan', "Don't change"]] as const;

/** The rule page: breadcrumb, program, the option cards and the floating save bar. */
function RulePage({ borderless, expand, lockCursor, audio, volume, frontVolume, frontLive, borderlessRef, expandRef, lockRef, customRef, trackRef, ...field }: RulePageProps) {
  const { picked, game } = field;
  return (
    <>
      <div className="mx-6 mb-3 flex items-center gap-1" style={{ fontFamily: display }}>
        <span className="text-[20px] leading-7 tracking-[0.55px]" style={{ color: c.muted, fontWeight: weight.title }}>Process rules</span>
        <FluentIcon name="chevronRight" size={12} className="mx-1 shrink-0" style={{ color: c.muted }} />
        <span className="min-w-0 flex-1 truncate text-[20px] leading-7 tracking-[0.55px]" style={{ fontWeight: weight.title }}>{picked ? game.title : 'Add app rule'}</span>
        <span className="ml-3 flex items-center gap-2" style={{ fontFamily: font }}>
          <span className="pb-0.5 text-[14px] leading-5" style={{ color: c.muted }}>Active</span>
          <ToggleSwitch on />
        </span>
      </div>

      <div className="flex flex-col px-6 pt-1">
        {/* A new rule types its program inline; once picked it becomes the chip of a saved rule. */}
        <div className="relative z-20 mb-[17px] flex items-center gap-2">
          {picked ? <ProgramChip {...field} /> : <ProgramField {...field} />}
          {picked ? <span className="flex-1" /> : null}
          <span className="ml-2 text-[13px]" style={{ color: c.muted }}>Settings</span>
          <Combo value="Own settings" width={220} />
        </div>

        <div className="flex gap-4">
          <div className="flex min-w-0 flex-1 flex-col">
            <GroupTitle first>Video</GroupTitle>
            <Card>
              <SwitchRows
                rows={[
                  { icon: 'window', title: 'Borderless window', hint: 'Turn off if the game has its own borderless mode.', on: borderless, ref: borderlessRef },
                  { icon: 'pin', title: 'Always on top' },
                  { icon: 'maximize', title: 'Max size / expand to screen', on: expand, ref: expandRef },
                  { icon: 'resize', title: 'Custom dimension', disabled: expand },
                ]}
              />
              <SwitchRow icon="monitor" title="Monitor and resolution" hint="Stays where it is, nothing changed" after={<FluentIcon name="chevronRight" className="rotate-90" />} />
              <SwitchRow icon="hideTaskbar" title="Hide taskbar" hint="On this game's monitor while it is in front." />
            </Card>

            <GroupTitle>Audio</GroupTitle>
            <Card>
              <div className="flex flex-col p-3.5">
                <div className="flex items-center gap-3">
                  <span className="flex-1 text-[14px]">Game volume</span>
                  <Segmented value={audio} customRef={customRef} />
                </div>
                {audio === 'custom' ? (
                  <>
                    <VolumeRow label="In front" value={frontVolume} live={frontLive} />
                    <VolumeRow label="In background" value={volume} trackRef={trackRef} />
                  </>
                ) : null}
                {audio === 'off' ? null : (
                  <p className="mt-2 text-[11px] leading-[14px] tracking-[0.035em]" style={{ color: c.muted }}>
                    {audio === 'mute' ? 'Muted while the game is not in front.' : 'In front while you play, lowered while the game is not in front.'}
                  </p>
                )}
              </div>
              <SwitchRow icon="speaker1" title="Lower other apps" hint="Spotify.exe, Discord.exe to 30% while in front" on />
            </Card>
          </div>

          <div className="flex min-w-0 flex-1 flex-col">
            <GroupTitle first>Input</GroupTitle>
            <Card>
              <SwitchRows
                rows={[
                  { icon: 'lock', title: 'Lock cursor to window', hint: 'Alt+Tab to release the cursor.', on: lockCursor, ref: lockRef },
                  { icon: 'cursorOff', title: 'Hide mouse cursor', hint: 'Alt+Tab to show the cursor again.' },
                  { icon: 'menuList', title: 'Remove game menus', hint: 'Hide the window menu bar while the rule is active.' },
                ]}
              />
            </Card>

            <GroupTitle>Performance</GroupTitle>
            <Card className="gap-3 p-3.5">
              {perfRows.map(([label, value]) => (
                <div key={label} className="flex items-center gap-3">
                  <span className="flex-1 text-[14px]">{label}</span>
                  <Combo value={value} width={170} />
                </div>
              ))}
              <p className="text-[11px] leading-[14px] tracking-[0.035em]" style={{ color: c.muted }}>While in front. Your previous plan comes back afterwards.</p>
            </Card>
          </div>
        </div>
      </div>

      {/* Floating save bar of an unsaved rule; the page scrolls underneath it. */}
      <div
        className="absolute inset-x-4 bottom-4 z-30 flex items-center gap-2 rounded-[10px] p-1.5 transition-[opacity,transform] duration-[167ms] motion-reduce:transition-none"
        style={{
          backgroundColor: c.flyout,
          border: `1px solid ${c.flyoutEdge}`,
          boxShadow: '0 8px 24px rgba(0, 0, 0, 0.35)',
          opacity: picked ? 1 : 0,
          transform: picked ? 'none' : 'translateY(12px)',
          transitionTimingFunction: 'cubic-bezier(0.1, 0.9, 0.2, 1)',
        }}
      >
        <span className="flex-1 pl-2" style={{ color: c.muted }}>Unsaved changes</span>
        <span className="flex h-8 items-center rounded-md px-3.5 pb-0.5" style={control}>Discard</span>
        <span className="flex h-8 items-center rounded-md px-3.5 pb-0.5" style={{ backgroundColor: c.accent, color: c.accentText }}>Save</span>
      </div>
    </>
  );
}

const pageEase = 'cubic-bezier(0.1, 0.9, 0.2, 1)';

/** One page of the content pane. Like the app's page switch, the old page goes at once and the new one grows in (drill-in, 200 ms). */
const PageLayer = ({ visible, className = '', children }: { visible: boolean; className?: string; children: ReactNode }) => (
  <div
    aria-hidden={!visible}
    className={`absolute inset-0 motion-reduce:transition-none ${className}`}
    style={{
      opacity: visible ? 1 : 0,
      transform: visible ? 'none' : 'scale(0.96)',
      transition: visible ? `opacity 200ms ${pageEase}, transform 200ms ${pageEase}` : 'none',
    }}
  >
    {children}
  </div>
);

export type AppPage = 'games' | 'rule';

export type AppWindowProps = RulePageProps & GamesPageProps & { page: AppPage };

/** The app in its 800x800 window (dark theme, compact pane), drawn to match real captures. */
export function AppWindow({ page, gamesLoaded, coverHover, coverPressed, coverRef, ...rule }: AppWindowProps) {
  return (
    <div className="flex flex-col text-white" style={{ width: APP_SIZE, height: APP_SIZE, fontFamily: font, fontSize: 14, fontWeight: weight.text, backgroundColor: c.window }}>
      <TitleBar />
      <div className="flex min-h-0 flex-1">
        <NavPane active={page === 'games' ? 'games' : 'monitor'} />
        <div className="relative min-w-0 flex-1 overflow-hidden rounded-tl-xl border-l border-t" style={{ backgroundColor: c.layer, borderColor: c.layerEdge }}>
          <PageLayer visible={page === 'games'}>
            <GamesPage gamesLoaded={gamesLoaded} coverHover={coverHover} coverPressed={coverPressed} coverRef={coverRef} />
          </PageLayer>
          <PageLayer visible={page === 'rule'} className="pt-[19px]">
            <RulePage {...rule} />
          </PageLayer>
        </div>
      </div>
    </div>
  );
}
