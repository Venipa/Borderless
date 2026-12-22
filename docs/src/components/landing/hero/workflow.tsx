import { PauseIcon, PlayIcon } from 'lucide-react';
import { useEffect, useReducer, useRef, useState, type RefObject } from 'react';
import { cn } from '@/lib/cn';
import { Scene, SCENE } from './scene';
import { useFitScale } from './use-fit-scale';
import { delayFor, indexOfPhase, initialPlayer, playerReducer, sceneAt, scenarioOrder, scenarios } from './workflow-state';

const REDUCED_MOTION = '(prefers-reduced-motion: reduce)';

function useStageActivity(ref: RefObject<HTMLElement | null>) {
  const [onScreen, setOnScreen] = useState(true);
  const [tabVisible, setTabVisible] = useState(true);

  useEffect(() => {
    const el = ref.current;
    if (!el) return;
    const observer = new IntersectionObserver(([entry]) => setOnScreen(entry?.isIntersecting ?? true));
    observer.observe(el);
    const onVisibility = () => setTabVisible(!document.hidden);
    document.addEventListener('visibilitychange', onVisibility);
    return () => {
      observer.disconnect();
      document.removeEventListener('visibilitychange', onVisibility);
    };
  }, [ref]);

  return onScreen && tabVisible;
}

const description =
  'Animation of two workflows, one after the other. Elden Ring: the Games page of Borderless scans the PC and shows the installed games as covers; click the Elden Ring cover to open its new rule, where the program chip names the game and an Unsaved changes bar appears, then switch on Borderless window so the title bar and border disappear, then switch on Max size / expand to screen so the game fills the desktop while Borderless minimizes to the tray. Aion 2: on a new rule, type into the program field and pick the game from the running processes, switch on Lock cursor to window, choose Custom game volume, where In front shows its own level of 80 read from the game and In background starts at 30, and drag In background down to 10 percent. With Borderless in front the game volume fades down from 80 to 10 in equal decibel steps, and when Borderless minimizes to the tray it fades back up to 80. Last, show the game window keeping the cursor inside it.';

/** Looping walkthrough of the rule editor: stage, step chips and a play/pause control. */
export function Workflow() {
  const stage = useRef<HTMLDivElement>(null);
  const scale = useFitScale(stage, SCENE.width);
  const active = useStageActivity(stage);
  const [state, dispatch] = useReducer(playerReducer, initialPlayer);

  useEffect(() => {
    if (window.matchMedia(REDUCED_MOTION).matches) dispatch({ type: 'settle' });
  }, []);

  const scenario = scenarios[state.scenario];
  const running = state.playing && active;
  useEffect(() => {
    if (!running) return;
    const timer = setTimeout(() => dispatch({ type: 'tick' }), delayFor(scenario, state.index));
    return () => clearTimeout(timer);
  }, [running, state.index, state.scenario, scenario]);

  const scene = sceneAt(scenario, state.index);

  return (
    <div className="mx-auto w-full max-w-5xl">
      <div
        ref={stage}
        className="relative aspect-video w-full select-none overflow-hidden rounded-2xl border border-fd-border bg-[#0f2a5a] shadow-2xl shadow-black/30"
      >
        <div aria-hidden>
          <Scene scenario={scenario} scene={scene} scale={scale} index={state.index} />
        </div>
        <div role="group" aria-label="Scenario" className="absolute left-3 top-3 z-40 flex gap-1 rounded-full bg-black/55 p-1 backdrop-blur">
          {scenarioOrder.map((id) => (
            <button
              key={id}
              type="button"
              onClick={() => dispatch({ type: 'scenario', id })}
              aria-pressed={state.scenario === id}
              className={cn(
                'rounded-full px-3 py-1 text-xs font-semibold text-white transition-colors motion-reduce:transition-none focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-white',
                state.scenario === id ? 'bg-white/25' : 'text-white/70 hover:bg-white/10',
              )}
            >
              {scenarios[id].label}
            </button>
          ))}
        </div>
        <button
          type="button"
          onClick={() => dispatch({ type: 'toggle' })}
          aria-label={state.playing ? 'Pause animation' : state.index === scenario.phases.length - 1 ? 'Replay animation' : 'Play animation'}
          className="absolute right-3 top-3 z-40 grid size-9 place-items-center rounded-full bg-black/55 text-white backdrop-blur transition-colors hover:bg-black/75 motion-reduce:transition-none focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-white"
        >
          {state.playing ? <PauseIcon aria-hidden className="size-4" /> : <PlayIcon aria-hidden className="size-4" />}
        </button>
      </div>
      <p className="sr-only">{description}</p>

      <ol className="mt-5 grid gap-2 sm:flex sm:justify-center sm:gap-3">
        {scenario.steps.map((step) => (
          <li key={step.id}>
            <button
              type="button"
              onClick={() => dispatch({ type: 'goto', index: indexOfPhase(scenario, step.phase) })}
              aria-current={scene.step === step.id ? 'step' : undefined}
              className={cn(
                'flex w-full items-center gap-2.5 rounded-full border px-4 py-2 text-sm font-medium transition-colors motion-reduce:transition-none focus-visible:outline-2 focus-visible:outline-offset-2 focus-visible:outline-fd-ring',
                scene.step === step.id
                  ? 'border-fd-primary/60 bg-fd-primary/10 text-fd-foreground'
                  : 'border-fd-border text-fd-muted-foreground hover:bg-fd-accent hover:text-fd-foreground',
              )}
            >
              <span
                className={cn(
                  'grid size-5 place-items-center rounded-full text-xs font-semibold',
                  scene.step === step.id ? 'bg-brand text-white' : 'bg-fd-muted text-fd-muted-foreground',
                )}
              >
                {step.id}
              </span>
              {step.label}
            </button>
          </li>
        ))}
      </ol>
      <p className="mt-3 text-center text-xs text-fd-muted-foreground">Elden Ring and Aion 2 screenshots with a mock of the app. Not a real recording.</p>
    </div>
  );
}
