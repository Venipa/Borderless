export type ScenarioId = 'elden' | 'aion';
export type StepId = 1 | 2 | 3;
export type CursorTarget =
  | 'rest' | 'cover' | 'field' | 'pick' | 'borderless' | 'expand' | 'lock' | 'custom'
  | 'thumbFrom' | 'thumbTo' | 'game' | 'edge' | 'hidden';
export type AudioMode = 'off' | 'mute' | 'custom';

export interface SceneState {
  step: StepId;
  /** The app's page: the Games covers or the rule page. */
  page: 'games' | 'rule';
  /** The Games page shows its skeleton until the scan ends. */
  gamesLoaded: boolean;
  coverHover: boolean;
  coverPressed: boolean;
  cursor: CursorTarget;
  /** The cursor presses down in this phase. */
  click: boolean;
  /** Text typed into the executable search field. */
  query: string;
  pickerOpen: boolean;
  picked: boolean;
  borderlessOn: boolean;
  frameless: boolean;
  expandOn: boolean;
  expanded: boolean;
  minimized: boolean;
  lockOn: boolean;
  audio: AudioMode;
  /** In background level (%). */
  volume: number;
  /** In front level (%); the rule has none stored, so it shows the game's own level with a dot. */
  frontVolume: number;
  frontLive: boolean;
  /** Windows volume flyout over the game: its level follows the game's fade between front and background. */
  flyout: { visible: boolean; level: number; fadeMs: number };
  /** Accent outline and pill on the game window while the cursor is locked in. */
  lockOutline: boolean;
}

interface Step {
  id: StepId;
  label: string;
  /** The step is current from this phase on. */
  phase: string;
}

export interface Scenario {
  id: ScenarioId;
  label: string;
  image: string;
  exe: string;
  title: string;
  /** Typed into the program field; without it the game is picked from the Games page. */
  query?: string;
  steps: readonly Step[];
  phases: readonly string[];
  /** How long each phase stays before the next one starts (ms). */
  duration: Record<string, number>;
  /** Scenario-specific parts of the scene; the shared typing and picking come from sceneAt. */
  scene: (reached: (phase: string) => boolean, phase: string) => Partial<SceneState>;
}

/** The game's own volume, used as In front and as the level it returns to. */
const GAME_LEVEL = 80;

const pickPhases = ['start', 'toField', 'clickField', 'type1', 'type2', 'type3', 'toPick', 'clickPick', 'picked'] as const;
const pickDuration = { start: 900, toField: 1000, clickField: 450, type1: 220, type2: 220, type3: 700, toPick: 900, clickPick: 450, picked: 1000 };

const elden: Scenario = {
  id: 'elden',
  label: 'ELDEN RING',
  image: '/elden-ring.webp',
  exe: 'eldenring.exe',
  title: 'ELDEN RING™',
  steps: [
    { id: 1, label: 'Pick from Games', phase: 'scan' },
    { id: 2, label: 'Borderless', phase: 'toBorderless' },
    { id: 3, label: 'Expand to screen', phase: 'toExpand' },
  ],
  phases: ['scan', 'covers', 'toCover', 'hover', 'clickCover', 'opened', 'toBorderless', 'clickBorderless', 'frameless', 'toExpand', 'clickExpand', 'expand', 'minimize', 'hold'],
  duration: { scan: 1500, covers: 800, toCover: 900, hover: 400, clickCover: 450, opened: 1200, toBorderless: 1300, clickBorderless: 500, frameless: 1500, toExpand: 1300, clickExpand: 500, expand: 1700, minimize: 1000, hold: 2000 },
  scene: (reached, phase) => ({
    cursor: reached('minimize') ? 'hidden' : reached('toExpand') ? 'expand' : reached('toBorderless') ? 'borderless' : reached('toCover') ? 'cover' : undefined,
    click: phase === 'clickCover' || undefined,
    page: reached('opened') ? 'rule' : 'games',
    gamesLoaded: reached('covers'),
    coverHover: reached('hover'),
    coverPressed: phase === 'clickCover',
    picked: reached('opened'),
    audio: 'custom',
    volume: 20,
    borderlessOn: reached('clickBorderless'),
    frameless: reached('frameless'),
    expandOn: reached('clickExpand'),
    expanded: reached('expand'),
    minimized: reached('minimize'),
  }),
};

const aion: Scenario = {
  id: 'aion',
  label: 'AION2',
  image: '/aion-2.webp',
  exe: 'Aion2.exe',
  title: 'AION2',
  query: 'aion',
  steps: [
    { id: 1, label: 'Pick the game', phase: 'start' },
    { id: 2, label: 'Lock cursor', phase: 'toLock' },
    { id: 3, label: '10% in background', phase: 'toCustom' },
  ],
  phases: [
    ...pickPhases,
    'toLock', 'clickLock', 'locked',
    'toCustom', 'clickCustom', 'custom', 'toThumb', 'grab', 'drag', 'dragged',
    'flyoutIn', 'flyoutDown', 'minimize', 'flyoutOut',
    'toGame', 'clamp', 'hold',
  ],
  duration: {
    ...pickDuration,
    toLock: 1300, clickLock: 500, locked: 700,
    toCustom: 1300, clickCustom: 500, custom: 600, toThumb: 900, grab: 350, drag: 1100, dragged: 600,
    flyoutIn: 600, flyoutDown: 1800, minimize: 2000, flyoutOut: 700,
    toGame: 1100, clamp: 1500, hold: 2200,
  },
  scene: (reached, phase) => {
    const down = reached('flyoutDown') && !reached('minimize');
    return {
      cursor: reached('clamp') ? 'edge' : reached('toGame') ? 'game' : reached('drag') ? 'thumbTo' : reached('toThumb') ? 'thumbFrom' : reached('toCustom') ? 'custom' : reached('toLock') ? 'lock' : undefined,
      lockOn: reached('clickLock'),
      audio: reached('clickCustom') ? 'custom' : 'off',
      volume: reached('drag') ? 10 : 30,
      minimized: reached('minimize'),
      // Slowed from the app's 250 ms down / 600 ms up so the curve is visible.
      flyout: { visible: reached('flyoutIn') && !reached('flyoutOut'), level: down ? 10 : GAME_LEVEL, fadeMs: down ? 1200 : 1600 },
      lockOutline: reached('clamp'),
      click: ['clickLock', 'clickCustom', 'grab'].includes(phase),
    };
  },
};

export const scenarios: Record<ScenarioId, Scenario> = { elden, aion };
export const scenarioOrder: readonly ScenarioId[] = ['elden', 'aion'];

const baseScene = (): SceneState => ({
  step: 1,
  page: 'rule',
  gamesLoaded: false,
  coverHover: false,
  coverPressed: false,
  cursor: 'rest',
  click: false,
  query: '',
  pickerOpen: false,
  picked: false,
  borderlessOn: false,
  frameless: false,
  expandOn: false,
  expanded: false,
  minimized: false,
  lockOn: false,
  audio: 'off',
  volume: 30,
  frontVolume: GAME_LEVEL,
  frontLive: true,
  flyout: { visible: false, level: GAME_LEVEL, fadeMs: 1600 },
  lockOutline: false,
});

export const indexOfPhase = (scenario: Scenario, phase: string) => scenario.phases.indexOf(phase);
export const lastIndex = (scenario: Scenario) => scenario.phases.length - 1;

export function sceneAt(scenario: Scenario, index: number): SceneState {
  const at = (phase: string) => scenario.phases.indexOf(phase);
  const reached = (phase: string) => at(phase) !== -1 && index >= at(phase);
  const phase = scenario.phases[index] ?? '';
  const typed = reached('type3') ? 3 : reached('type2') ? 2 : reached('type1') ? 1 : 0;
  const shared: Partial<SceneState> = {
    cursor: reached('toPick') ? 'pick' : reached('toField') ? 'field' : 'rest',
    step: [...scenario.steps].reverse().find((s) => reached(s.phase))?.id ?? 1,
    click: ['clickField', 'clickPick', 'clickBorderless', 'clickExpand'].includes(phase),
    query: scenario.query?.slice(0, typed) ?? '',
    pickerOpen: reached('clickField') && !reached('clickPick'),
    picked: reached('clickPick'),
  };
  const specific = scenario.scene(reached, phase);
  // Drop undefined so a scenario can leave a field to the shared value.
  const defined = Object.fromEntries(Object.entries(specific).filter(([, v]) => v !== undefined));
  return { ...baseScene(), ...shared, ...defined };
}

export interface PlayerState {
  scenario: ScenarioId;
  index: number;
  playing: boolean;
}

export type PlayerAction =
  | { type: 'tick' }
  | { type: 'goto'; index: number }
  | { type: 'scenario'; id: ScenarioId }
  | { type: 'toggle' }
  /** Static end state of the first scenario for visitors who prefer reduced motion. */
  | { type: 'settle' };

export const initialPlayer: PlayerState = { scenario: 'elden', index: 0, playing: true };

export function playerReducer(state: PlayerState, action: PlayerAction): PlayerState {
  const current = scenarios[state.scenario];
  switch (action.type) {
    case 'tick': {
      if (state.index < lastIndex(current)) return { ...state, index: state.index + 1 };
      const next = scenarioOrder[(scenarioOrder.indexOf(state.scenario) + 1) % scenarioOrder.length] ?? 'elden';
      return { ...state, scenario: next, index: 0 };
    }
    case 'goto':
      return { ...state, index: action.index };
    case 'scenario':
      return { ...state, scenario: action.id, index: 0 };
    case 'toggle':
      // Resuming from the held end state replays this scenario from the start.
      return state.playing ? { ...state, playing: false } : { ...state, index: state.index === lastIndex(current) ? 0 : state.index, playing: true };
    case 'settle':
      return { scenario: 'elden', index: lastIndex(scenarios.elden), playing: false };
  }
}

export const delayFor = (scenario: Scenario, index: number) => scenario.duration[scenario.phases[index] ?? 'start'] ?? 1000;
