// BlazorMotion Web Animations API adapter.
//
// Loaded lazily from .NET via IJSRuntime.InvokeAsync<IJSObjectReference>("import", ...).
// Dependency-free: no runtime packages, no DOM globals beyond the element passed in.
//
// Payload shape (camelCase, as serialised from Interop/MotionPayload.cs):
//
//   AnimationPayload = {
//     keyframes: [{ properties: { [cssProperty]: string }, offset: number | null }],
//     timing: {
//       duration:  number,          // ms
//       delay:     number,          // ms
//       easing:    string,          // CSS timing function
//       iterations: number | null,  // null = infinite
//       direction: "normal" | "reverse" | "alternate",
//       fill:      "forwards" | "none",
//     },
//   }
//
//   TimelineEntry = { target: Element, animation: AnimationPayload, startAt: number }  // startAt in ms
//
// Ids returned by animate/playTimeline index a module-level registry. An entry is removed
// when its animation finishes or is cancelled, so later calls with that id are no-ops
// (finished() resolves false for an unknown id). The outcome of each animation is stored
// in a separate map and is removed when it is read. The map is cleaned up when it exceeds
// a certain size.

const animations = new Map();
const outcomes = new Map();
let nextId = 1;
let respectReducedMotion = true;
const MAX_OUTCOMES = 1000;

function cleanUpOutcomes() {
  if (outcomes.size > MAX_OUTCOMES) {
    const oldestId = outcomes.keys().next().value;
    outcomes.delete(oldestId);
  }
}

/**
 * Receives the global settings from MotionOptions. Called once, right after the module is imported.
 * With respectReducedMotion on, animations jump to their end state while prefers-reduced-motion: reduce matches.
 * @param {{ respectReducedMotion: boolean }} options
 */
export function configure(options) {
  respectReducedMotion = options?.respectReducedMotion !== false;
}

function requireElement(element, method, api) {
  if (element == null || typeof element[api] !== "function") {
    throw new Error(
      `blazor-motion: ${method} needs a rendered element with the Web Animations API (${api}()); got ${element === null ? "null" : typeof element}.`
    );
  }
}

function toKeyframes(keyframes) {
  return keyframes.map(({ properties, offset }) =>
    offset == null ? { ...properties } : { ...properties, offset }
  );
}

// Checked on every call, so a change to the OS setting applies to the next animation.
// Without matchMedia (non-browser hosts) the query is treated as not matching.
function reducedMotionActive() {
  return respectReducedMotion && globalThis.matchMedia?.("(prefers-reduced-motion: reduce)")?.matches === true;
}

function toOptions(timing) {
  if (reducedMotionActive()) {
    // Keyframes, fill and direction are kept, so the end state is still applied and finished() resolves true.
    // playTimeline's startAt goes into delay, so it is dropped here too.
    return {
      duration: 0,
      delay: 0,
      easing: timing.easing,
      iterations: 1,
      direction: timing.direction,
      fill: timing.fill,
    };
  }

  return {
    duration: timing.duration,
    delay: timing.delay,
    easing: timing.easing,
    iterations: timing.iterations ?? Infinity,
    direction: timing.direction,
    fill: timing.fill,
  };
}

/**
 * Starts an animation on an element and registers it.
 * @param {Element} element
 * @param {object} payload AnimationPayload (see header).
 * @returns {number} Id used by the other exports.
 */
export function animate(element, payload) {
  requireElement(element, "animate", "animate");

  const animation = element.animate(
    toKeyframes(payload.keyframes),
    toOptions(payload.timing)
  );

  const id = nextId++;
  animations.set(id, animation);

  // Store the outcome of the animation when it settles
  const storeOutcome = (outcome) => {
    outcomes.set(id, outcome);
    cleanUpOutcomes();
  };

  // Handle the rejection that cancel() causes so it is not reported as unhandled,
  // and drop the entry once the animation is over either way.
  const remove = () => {
    animations.delete(id);
    storeOutcome(true);
  };

  animation.finished.then(remove, () => {
    animations.delete(id);
    storeOutcome(false);
  });

  return id;
}

/**
 * Resolves when the animation finishes: true on finish, false on cancel.
 * Never rejects. An unknown id (already finished or cancelled) resolves false.
 * @param {number} id
 * @returns {Promise<boolean>}
 */
export function finished(id) {
  const outcome = outcomes.get(id);
  if (outcome !== undefined) {
    outcomes.delete(id);
    return Promise.resolve(outcome);
  }

  const animation = animations.get(id);
  if (!animation) {
    return Promise.resolve(false);
  }

  return animation.finished.then(() => {
    outcomes.delete(id);
    return true;
  }, () => {
    outcomes.delete(id);
    return false;
  });
}

/** Pauses a registered animation. No-op for an unknown id. */
export function pause(id) {
  animations.get(id)?.pause();
}

/** Resumes a registered animation. No-op for an unknown id. */
export function play(id) {
  animations.get(id)?.play();
}

/** Cancels a registered animation and removes its entry. No-op for an unknown id. */
export function cancel(id) {
  const animation = animations.get(id);
  if (!animation) {
    return;
  }

  animations.delete(id);
  animation.cancel();
  outcomes.set(id, false);
  cleanUpOutcomes();
}

/**
 * Starts several animations, each delayed by its startAt.
 * If one entry fails to start, the ones already started are cancelled and the error is rethrown.
 * @param {Array<{target: Element, animation: object, startAt: number}>} entries
 * @returns {number[]} One id per entry, in the same order.
 */
export function playTimeline(entries) {
  const ids = [];

  try {
    for (const { target, animation, startAt } of entries) {
      ids.push(
        animate(target, {
          keyframes: animation.keyframes,
          timing: { ...animation.timing, delay: animation.timing.delay + startAt },
        })
      );
    }
  } catch (error) {
    ids.forEach(cancel);
    throw error;
  }

  return ids;
}

/**
 * Cancels every animation running on an element, including ones not started through this module.
 * @param {Element} element
 */
export function cancelAll(element) {
  requireElement(element, "cancelAll", "getAnimations");

  element.getAnimations().forEach((animation) => animation.cancel());
}
