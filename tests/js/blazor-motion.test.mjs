// Tests for wwwroot/blazor-motion.js. Run with: node --test tests/js
// Elements are hand-written fakes; no browser or npm package is involved.
import { afterEach, describe, it, mock } from "node:test";
import assert from "node:assert/strict";

const MODULE_URL = new URL("../../src/blazor-motion/wwwroot/blazor-motion.js", import.meta.url);

// The module keeps its registry at module level, so each test loads its own instance.
let instanceCount = 0;
function load() {
  return import(`${MODULE_URL.href}?instance=${++instanceCount}`);
}

const DEFAULT_KEYFRAMES = [
  { properties: { opacity: "0" }, offset: null },
  { properties: { opacity: "1" }, offset: null },
];
const DEFAULT_TIMING = {
  duration: 300,
  delay: 0,
  easing: "ease-out",
  iterations: 1,
  direction: "normal",
  fill: "forwards",
};

function payload({ keyframes = DEFAULT_KEYFRAMES, timing = {} } = {}) {
  return { keyframes, timing: { ...DEFAULT_TIMING, ...timing } };
}

function fakeAnimation() {
  let resolveFinished;
  let rejectFinished;
  const finished = new Promise((resolve, reject) => {
    resolveFinished = resolve;
    rejectFinished = reject;
  });
  return {
    finished,
    pause: mock.fn(),
    play: mock.fn(),
    cancel: mock.fn(),
    finish() {
      resolveFinished();
    },
    abort(reason = new Error("aborted")) {
      rejectFinished(reason);
    },
  };
}

function fakeElement() {
  const element = {
    started: [], // { keyframes, options, animation } in call order
    running: [], // what getAnimations() returns
    animate: mock.fn((keyframes, options) => {
      const animation = fakeAnimation();
      element.started.push({ keyframes, options, animation });
      return animation;
    }),
    getAnimations: mock.fn(() => element.running),
  };
  return element;
}

const settle = () => new Promise((resolve) => setImmediate(resolve));

describe("animate", () => {
  it("flattens {properties, offset} into WAAPI keyframes", async () => {
    const { animate } = await load();
    const el = fakeElement();

    animate(el, payload({
      keyframes: [
        { properties: { opacity: "0" }, offset: null },
        { properties: { opacity: "0.5", transform: "scale(2)" }, offset: 0.25 },
        { properties: { opacity: "1" }, offset: 0 },
      ],
    }));

    const [keyframes] = el.animate.mock.calls[0].arguments;
    assert.deepStrictEqual(keyframes, [
      { opacity: "0" },
      { opacity: "0.5", transform: "scale(2)", offset: 0.25 },
      { opacity: "1", offset: 0 },
    ]);
  });

  it("omits offset entirely when it is null", async () => {
    const { animate } = await load();
    const el = fakeElement();

    animate(el, payload());

    for (const keyframe of el.started[0].keyframes) {
      assert.equal("offset" in keyframe, false);
    }
  });

  it("maps iterations null to Infinity and passes a number through", async () => {
    const { animate } = await load();
    const el = fakeElement();

    animate(el, payload({ timing: { iterations: null } }));
    animate(el, payload({ timing: { iterations: 3 } }));

    assert.equal(el.started[0].options.iterations, Infinity);
    assert.equal(el.started[1].options.iterations, 3);
  });

  it("forwards duration, delay, easing, direction and fill", async () => {
    const { animate } = await load();
    const el = fakeElement();

    animate(el, payload({
      timing: {
        duration: 450,
        delay: 150,
        easing: "cubic-bezier(0.2, 0, 0, 1)",
        iterations: 2,
        direction: "alternate",
        fill: "none",
      },
    }));

    assert.deepStrictEqual(el.started[0].options, {
      duration: 450,
      delay: 150,
      easing: "cubic-bezier(0.2, 0, 0, 1)",
      iterations: 2,
      direction: "alternate",
      fill: "none",
    });
  });

  it("returns increasing, unique ids", async () => {
    const { animate } = await load();
    const el = fakeElement();

    const first = animate(el, payload());
    const second = animate(el, payload());
    const third = animate(el, payload());

    assert.equal(typeof first, "number");
    assert.ok(first < second && second < third);
  });

  it("throws the documented error for null, undefined and an object without animate()", async () => {
    const { animate } = await load();

    for (const target of [null, undefined, {}]) {
      assert.throws(
        () => animate(target, payload()),
        /blazor-motion: animate needs a rendered element with the Web Animations API \(animate\(\)\)/
      );
    }
  });
});

describe("finished", () => {
  it("resolves true when the animation finishes", async () => {
    const { animate, finished } = await load();
    const el = fakeElement();
    const id = animate(el, payload());

    const result = finished(id);
    el.started[0].animation.finish();

    assert.equal(await result, true);
  });

  it("resolves false when the animation rejects, without rejecting itself", async () => {
    const { animate, finished } = await load();
    const el = fakeElement();
    const id = animate(el, payload());

    const result = finished(id);
    el.started[0].animation.abort();

    assert.equal(await result, false);
  });

  it("reports the outcome after the animation has settled", async () => {
    const { animate, finished } = await load();
    const el = fakeElement();
    const finishedId = animate(el, payload());
    const abortedId = animate(el, payload());

    el.started[0].animation.finish();
    el.started[1].animation.abort();
    await settle();

    assert.equal(await finished(finishedId), true);
    assert.equal(await finished(abortedId), false);
  });

  it("resolves false for an unknown id", async () => {
    const { finished } = await load();

    assert.equal(await finished(12345), false);
  });
});

describe("pause, play and cancel", () => {
  it("call through to the animation for a live id", async () => {
    const { animate, pause, play, cancel } = await load();
    const el = fakeElement();
    const id = animate(el, payload());
    const animation = el.started[0].animation;

    pause(id);
    play(id);
    cancel(id);

    assert.equal(animation.pause.mock.callCount(), 1);
    assert.equal(animation.play.mock.callCount(), 1);
    assert.equal(animation.cancel.mock.callCount(), 1);
  });

  it("are silent no-ops for an unknown id", async () => {
    const { animate, pause, play, cancel } = await load();
    const el = fakeElement();
    animate(el, payload());
    const animation = el.started[0].animation;

    assert.doesNotThrow(() => pause(999));
    assert.doesNotThrow(() => play(999));
    assert.doesNotThrow(() => cancel(999));

    assert.equal(animation.pause.mock.callCount(), 0);
    assert.equal(animation.play.mock.callCount(), 0);
    assert.equal(animation.cancel.mock.callCount(), 0);
  });

  it("cancel removes the entry so a second cancel does not reach the animation again", async () => {
    const { animate, pause, cancel } = await load();
    const el = fakeElement();
    const id = animate(el, payload());
    const animation = el.started[0].animation;

    cancel(id);
    cancel(id);
    pause(id);

    assert.equal(animation.cancel.mock.callCount(), 1);
    assert.equal(animation.pause.mock.callCount(), 0);
  });

  it("makes finished() resolve false after cancel", async () => {
    const { animate, cancel, finished } = await load();
    const el = fakeElement();
    const id = animate(el, payload());

    cancel(id);

    assert.equal(await finished(id), false);
  });
});

describe("playTimeline", () => {
  it("returns one id per entry, in entry order", async () => {
    const { playTimeline, pause } = await load();
    const first = fakeElement();
    const second = fakeElement();
    const third = fakeElement();

    const ids = playTimeline([
      { target: first, animation: payload(), startAt: 0 },
      { target: second, animation: payload(), startAt: 100 },
      { target: third, animation: payload(), startAt: 200 },
    ]);

    assert.equal(ids.length, 3);
    assert.ok(ids[0] < ids[1] && ids[1] < ids[2]);
    assert.equal(first.animate.mock.callCount(), 1);
    assert.equal(second.animate.mock.callCount(), 1);
    assert.equal(third.animate.mock.callCount(), 1);

    pause(ids[1]);
    assert.equal(second.started[0].animation.pause.mock.callCount(), 1);
    assert.equal(first.started[0].animation.pause.mock.callCount(), 0);
  });

  it("adds startAt to each delay without mutating the input", async () => {
    const { playTimeline } = await load();
    const el = fakeElement();
    const entries = [
      { target: el, animation: payload({ timing: { delay: 100 } }), startAt: 250 },
      { target: el, animation: payload({ timing: { delay: 0 } }), startAt: 0 },
    ];
    const snapshot = structuredClone(entries.map(({ animation, startAt }) => ({ animation, startAt })));

    playTimeline(entries);

    assert.equal(el.started[0].options.delay, 350);
    assert.equal(el.started[1].options.delay, 0);
    assert.deepStrictEqual(entries.map(({ animation, startAt }) => ({ animation, startAt })), snapshot);
  });

  it("cancels the earlier animations and rethrows when a later entry has an invalid target", async () => {
    const { playTimeline } = await load();
    const first = fakeElement();
    const second = fakeElement();

    assert.throws(
      () => playTimeline([
        { target: first, animation: payload(), startAt: 0 },
        { target: second, animation: payload(), startAt: 0 },
        { target: null, animation: payload(), startAt: 0 },
      ]),
      /blazor-motion: animate needs a rendered element/
    );

    assert.equal(first.started[0].animation.cancel.mock.callCount(), 1);
    assert.equal(second.started[0].animation.cancel.mock.callCount(), 1);
  });
});

describe("cancelAll", () => {
  it("cancels every animation returned by getAnimations()", async () => {
    const { cancelAll } = await load();
    const el = fakeElement();
    const a = fakeAnimation();
    const b = fakeAnimation();
    el.running = [a, b];

    cancelAll(el);

    assert.equal(el.getAnimations.mock.callCount(), 1);
    assert.equal(a.cancel.mock.callCount(), 1);
    assert.equal(b.cancel.mock.callCount(), 1);
  });

  it("throws the documented error for null, undefined and an object without getAnimations()", async () => {
    const { cancelAll } = await load();

    for (const target of [null, undefined, {}]) {
      assert.throws(
        () => cancelAll(target),
        /blazor-motion: cancelAll needs a rendered element with the Web Animations API \(getAnimations\(\)\)/
      );
    }
  });
});

describe("prefers-reduced-motion", () => {
  const QUERY = "(prefers-reduced-motion: reduce)";
  const hadMatchMedia = "matchMedia" in globalThis;
  const originalMatchMedia = globalThis.matchMedia;

  // Pretend the OS setting is `reduce`, and record which queries were asked.
  function stubMatchMedia(reduce) {
    const queries = [];
    globalThis.matchMedia = (query) => {
      queries.push(query);
      return { matches: reduce && query === QUERY };
    };
    return queries;
  }

  afterEach(() => {
    if (hadMatchMedia) {
      globalThis.matchMedia = originalMatchMedia;
    } else {
      delete globalThis.matchMedia;
    }
  });

  it("collapses duration, delay and iterations, keeping keyframes, fill, easing and direction", async () => {
    stubMatchMedia(true);
    const { animate } = await load();
    const el = fakeElement();
    const keyframes = [
      { properties: { opacity: "0" }, offset: 0 },
      { properties: { opacity: "1" }, offset: 1 },
    ];

    animate(el, payload({
      keyframes,
      timing: { duration: 800, delay: 150, iterations: null, easing: "ease-in", direction: "alternate", fill: "forwards" },
    }));

    const { options } = el.started[0];
    assert.equal(options.duration, 0);
    assert.equal(options.delay, 0);
    assert.equal(options.iterations, 1);
    assert.equal(options.easing, "ease-in");
    assert.equal(options.direction, "alternate");
    assert.equal(options.fill, "forwards");
    assert.deepStrictEqual(el.started[0].keyframes, [{ opacity: "0", offset: 0 }, { opacity: "1", offset: 1 }]);
  });

  it("resolves finished() as true, so the end state stays applied", async () => {
    stubMatchMedia(true);
    const { animate, finished } = await load();
    const el = fakeElement();

    const id = animate(el, payload());
    el.started[0].animation.finish();

    assert.equal(await finished(id), true);
  });

  it("collapses the startAt offset of playTimeline entries", async () => {
    stubMatchMedia(true);
    const { playTimeline } = await load();
    const el = fakeElement();

    playTimeline([
      { target: el, animation: payload({ timing: { delay: 100 } }), startAt: 250 },
      { target: el, animation: payload({ timing: { delay: 40 } }), startAt: 500 },
    ]);

    assert.equal(el.started[0].options.delay, 0);
    assert.equal(el.started[1].options.delay, 0);
    assert.equal(el.started[1].options.duration, 0);
  });

  it("keeps the original timing when the flag is false", async () => {
    stubMatchMedia(true);
    const { animate, configure } = await load();
    configure({ respectReducedMotion: false });
    const el = fakeElement();

    animate(el, payload({ timing: { duration: 800, delay: 150, iterations: null } }));

    assert.equal(el.started[0].options.duration, 800);
    assert.equal(el.started[0].options.delay, 150);
    assert.equal(el.started[0].options.iterations, Infinity);
  });

  it("keeps the original timing when the query does not match", async () => {
    stubMatchMedia(false);
    const { animate } = await load();
    const el = fakeElement();

    animate(el, payload({ timing: { duration: 800, delay: 150, iterations: 3 } }));

    assert.equal(el.started[0].options.duration, 800);
    assert.equal(el.started[0].options.delay, 150);
    assert.equal(el.started[0].options.iterations, 3);
  });

  it("keeps the original timing when matchMedia is not available", async () => {
    delete globalThis.matchMedia;
    const { animate } = await load();
    const el = fakeElement();

    animate(el, payload({ timing: { duration: 800, delay: 150 } }));

    assert.equal(el.started[0].options.duration, 800);
    assert.equal(el.started[0].options.delay, 150);
  });

  it("reads the query on every call, so a setting change applies to the next animation", async () => {
    let reduce = false;
    globalThis.matchMedia = (query) => ({ matches: reduce && query === QUERY });
    const { animate } = await load();
    const el = fakeElement();

    animate(el, payload({ timing: { duration: 800 } }));
    reduce = true;
    animate(el, payload({ timing: { duration: 800 } }));
    reduce = false;
    animate(el, payload({ timing: { duration: 800 } }));

    assert.deepStrictEqual(el.started.map(({ options }) => options.duration), [800, 0, 800]);
  });
});
