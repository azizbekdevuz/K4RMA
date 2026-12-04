const hero = document.querySelector(".duel");
const stage = hero.querySelector(".duel-stage");
const trial = document.getElementById("trial-result");
const reduced = matchMedia("(prefers-reduced-motion: reduce)");

// The two ends of the printed cord stay pinned to the characters in all 25 poses.
async function mountCord() {
  const plate = stage.querySelector(".cord-plate");
  const silk = plate.firstElementChild;
  const grip = stage.querySelector(".cord-grip");
  const images = ["home-cord-paper", "home-cord"].map(name => {
    const image = new Image();
    image.src = "assets/folio/" + name + ".webp";
    return image.decode();
  });
  try { await Promise.all(images); } catch { return; }
  plate.hidden = grip.hidden = false;
  let pointer;
  let frame = 12;
  let raf;
  function pose(value) {
    frame = Math.max(0, Math.min(24, value));
    const bend = (frame - 12) / 12;
    silk.style.backgroundPositionX = (Math.round(frame) / 24 * 100) + "%";
    grip.style.top = (79 - bend) + "%";
    stage.style.setProperty("--pull", reduced.matches ? "0deg" : (bend * 2.1) + "deg");
  }
  function release(amplitude) {
    cancelAnimationFrame(raf);
    if (reduced.matches || document.hidden) { pose(12); return; }
    const start = performance.now();
    function recoil(now) {
      const t = (now - start) / 1000;
      if (t >= 1.15 || reduced.matches) { pose(12); return; }
      pose(12 + amplitude * Math.cos(t * 18) * Math.exp(-t * 3.8));
      raf = requestAnimationFrame(recoil);
    }
    raf = requestAnimationFrame(recoil);
  }
  grip.addEventListener("pointerdown", event => {
    if (!event.isPrimary || event.button !== 0) return;
    cancelAnimationFrame(raf);
    grip.setPointerCapture(event.pointerId);
    pointer = {id:event.pointerId, x:event.clientX, y:event.clientY, startFrame:frame, travel:0};
    pose(frame === 12 ? 15 : frame);
  });
  grip.addEventListener("pointermove", event => {
    if (event.pointerId !== pointer?.id) return;
    const dx = event.clientX - pointer.x;
    const dy = event.clientY - pointer.y;
    pointer.travel = Math.max(pointer.travel, Math.hypot(dx, dy));
    const distance = Math.max(28, plate.clientHeight * .24);
    pose(pointer.startFrame + (dx * .5 - dy) / distance * 12);
  });
  function letGo(event) {
    if (event.pointerId !== pointer?.id) return;
    const tug = event.type === "pointerup" && pointer.travel < 5;
    pointer = null;
    release(tug ? 12 : frame - 12);
  }
  for (const type of ["pointerup", "pointercancel", "lostpointercapture"]) grip.addEventListener(type, letGo);
  // Keyboard and assistive activation generate a click without a pointer sequence.
  grip.addEventListener("click", event => { if (!event.detail) release(12); });
  const settle = () => { cancelAnimationFrame(raf); pose(12); };
  document.addEventListener("visibilitychange", () => { if (document.hidden) settle(); });
  reduced.addEventListener("change", settle);
  if (!reduced.matches && !document.hidden && hero.getBoundingClientRect().bottom > 0) release(-9);
}
mountCord();

const {gsap, ScrollTrigger} = window;
if (gsap && ScrollTrigger) {
  gsap.registerPlugin(ScrollTrigger);
  gsap.matchMedia().add("(prefers-reduced-motion: no-preference)", () => {
    const cuts = [0, 14.5, 36.2, 48.6, 75.1, 100];
    const panels = cuts.slice(0, -1).map((left, i) => {
      const pane = document.createElement("div");
      pane.className = "fold-panel";
      pane.style.clipPath = "inset(0 " + (100 - cuts[i + 1]) + "% 0 " + left + "%)";
      pane.style.transformOrigin = (i % 2 ? left : cuts[i + 1]) + "% 50%";
      stage.prepend(pane);
      return pane;
    });
    // The original print stays behind the hinged paper until the seams meet.
    const discardPanels = () => panels.forEach(pane => pane.remove());
    gsap.fromTo(panels, {rotationY:i => i % 2 ? -48 : 48, filter:"brightness(.68)"},
      {rotationY:0,filter:"brightness(1)",stagger:.075,duration:.88,ease:"power3.out",onComplete:discardPanels});
    gsap.from(".title-print", {clipPath:"inset(0 100% 0 0)",duration:.75,ease:"power3.out"});
    gsap.from(".duel-copy p, .duel .seal", {y:12,opacity:0,stagger:.1,duration:.5,delay:.18});
    gsap.timeline({scrollTrigger:{trigger:hero,start:"top top",end:"bottom top",scrub:.35},defaults:{ease:"none"}})
      .to(stage, {"--scene-scale":1.055}, 0)
      .to(".duel-copy", {yPercent:19}, 0);
    const fan = document.querySelector(".fan");
    const unfold = gsap.timeline({scrollTrigger:{trigger:fan,start:"top 98%",end:"48% 78%",scrub:.28}});
    unfold.fromTo(".fan-leaf.wave", {"--angle":"-12deg"}, {"--angle":"-48deg",ease:"sine.out"}, 0)
      .fromTo(".fan-leaf.guard", {"--angle":"12deg"}, {"--angle":"48deg",ease:"sine.out"}, 0);
    for (const film of document.querySelectorAll(".film")) {
      gsap.from(film, {y:26,clipPath:"inset(0 0 12% 0)",duration:.8,ease:"power3.out",
        scrollTrigger:{trigger:film,start:"top 96%",once:true}});
    }

    const layers = trial.querySelector(".strike-layers");
    const body = layers.querySelector(".strike-body");
    const ink = layers.querySelector(".strike-ink");
    const guardian = document.getElementById("trial-guardian");
    let sequence = 0;
    let impression;
    async function strike(technique) {
      const current = ++sequence;
      impression?.kill();
      if (trial.dataset.render === "form") {
        impression = gsap.fromTo(guardian, {clipPath:"inset(0 95% 0 0)",x:-10},
          {clipPath:"inset(0%)",x:0,duration:.44,ease:"power3.out",clearProps:"transform,clipPath"});
        return;
      }
      const path = "assets/folio/home-strike" + (technique === "rise" ? "" : "-" + technique);
      if (body.getAttribute("src") !== path + "-body.webp") {
        body.src = path + "-body.webp";
        ink.src = path + "-ink.webp";
      }
      try { await Promise.all([body.decode(), ink.decode()]); } catch { return; }
      if (current !== sequence || trial.dataset.render !== "print" || trial.dataset.preview !== technique) return;
      layers.hidden = false;
      trial.toggleAttribute("data-separated", true);
      const wave = technique === "wave";
      const rise = technique === "rise";
      const guard = technique === "guard";
      gsap.set(ink,{transformOrigin:rise ? "78% 33%" : wave ? "75% 40%" : "79% 50%"});
      impression = gsap.timeline();
      impression.fromTo(body,{xPercent:wave ? -4 : guard ? 3 : -1,yPercent:rise ? 5 : 1,rotation:rise ? -4 : 0},
        {xPercent:0,yPercent:0,rotation:0,duration:.46,ease:"power3.out"},0)
        .fromTo(ink,{opacity:0,rotation:rise ? -24 : guard ? -9 : 0,scale:guard ? .66 : .92,xPercent:wave ? -13 : 0,
          clipPath:guard ? "circle(6% at 79% 50%)" : wave ? "inset(0 90% 0 0)" : "inset(0 0 90% 0)"},
          {opacity:1,rotation:0,scale:1,xPercent:0,clipPath:guard ? "circle(110% at 79% 50%)" : "inset(0%)",duration:.52,ease:"power2.out"},.07);
    }
    const onForm = event => {
      const bounds = trial.getBoundingClientRect();
      if (bounds.top < innerHeight && bounds.bottom > 0) strike(event.detail);
    };
    trial.addEventListener("karma:form", onForm);
    ScrollTrigger.create({trigger:trial,start:"top 82%",once:true,onEnter:() => strike(trial.dataset.preview)});
    return () => {
      sequence++;
      discardPanels();
      impression?.kill();
      trial.removeEventListener("karma:form", onForm);
      trial.removeAttribute("data-separated");
      layers.hidden = true;
      gsap.set(guardian,{clearProps:"transform,clipPath"});
    };
  });
}
