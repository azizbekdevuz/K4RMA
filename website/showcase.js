const trial = document.getElementById("trial-result");

if (trial) {
  const skills = {
    wave: {name: "검기", newSkill: "관통베기", guardian: "검기형 수호자", opening: "거리를 두고 참격을 날립니다."},
    rise: {name: "상승베기", newSkill: "도약베기", guardian: "상승베기형 수호자", opening: "도약과 낙하 공격으로 지상과 공중을 위협합니다."},
    guard: {name: "방어", newSkill: "반격", guardian: "방어형 수호자", opening: "방패로 공격을 막으며 반격의 기회를 노립니다."}
  };
  const combinations = {
    wave: {rise: "높이를 바꾸며 공중에서 검기를 날립니다.", guard: "검막이 공격을 받아내고 반격의 검기를 돌려보냅니다."},
    rise: {wave: "도약 공격에 검기를 더해 사거리를 넓힙니다.", guard: "방벽을 세워 공중 공격과 방어를 연결합니다."},
    guard: {wave: "방패를 투척해 멀리 있는 제자까지 위협합니다.", rise: "방패를 내리쳐 지면에서 방벽을 솟게 합니다."}
  };
  const fan = document.querySelector(".fan");
  const buttons = [...fan.querySelectorAll("[data-skill]")];
  const reset = document.getElementById("reset-trial");
  const guardian = document.getElementById("trial-guardian");
  const strikePrint = trial.querySelector(".strike-print");
  const effect = document.getElementById("trial-effect");
  const title = document.getElementById("trial-form");
  const stage = document.getElementById("trial-stage");
  const copy = document.getElementById("trial-copy");
  const choices = document.getElementById("trial-choices");
  const order = [];
  const sequence = ["고유화할 기술 선택", "두 번째 수호자", "세 번째 수호자", "마지막 수호자"];
  let preview = null;
  let artVersion = 0;

  function display() {
    trial.querySelector(".strike-layers").hidden = true;
    trial.removeAttribute("data-separated");
    const path = preview && !order.includes(preview) ? [...order, preview] : order;
    const latest = path.at(-1) || "rise";
    const form = path[0] || latest;
    const portrait = path.length === 3 ? form + "-final" : path.join("-") || form;
    const woodcut = path.length <= 1;
    trial.dataset.render = woodcut ? "print" : "form";
    trial.dataset.preview = latest;
    const image = portrait === "guard-final" ? "hero-guardian" : "guardian-" + portrait;
    const url = "assets/" + image + ".webp";
    if (woodcut) {
      const printUrl = "assets/folio/home-strike" + (form === "rise" ? "" : "-" + form) + ".webp";
      if (strikePrint.getAttribute("src") !== printUrl) strikePrint.src = printUrl;
    } else if (guardian.getAttribute("src") !== url) guardian.src = url;
    effect.hidden = woodcut || !order.length;
    if (!effect.hidden) effect.src = "assets/effect-" + latest + ".webp";
    for (const button of buttons) {
      const key = button.dataset.skill;
      button.toggleAttribute("data-lit", key === latest);
      const index = order.indexOf(key);
      button.setAttribute("aria-disabled", String(index >= 0));
      button.querySelector(".skill-order").textContent = index < 0 ? "" : index + 1;
    }
    const version = ++artVersion;
    const graphic = woodcut ? strikePrint : guardian;
    graphic.decode().then(() => {
      if (version === artVersion) trial.dispatchEvent(new CustomEvent("karma:form", {detail: latest}));
    }).catch(() => {});
  }

  function commit() {
    preview = null;
    display();
    const first = order[0];
    const latest = order.at(-1);
    stage.textContent = sequence[order.length];
    title.textContent = first ? skills[first].guardian : "첫 선택이 수호자를 바꾼다.";
    copy.textContent = order.length === 3 ? "세 원형 기술을 모두 계승했습니다. 처음 선택한 전투 방식에 새로운 연계가 더해집니다."
      : order.length === 2 ? combinations[first][latest]
      : first ? skills[first].opening : "부챗살을 누르거나 옆으로 훑어 기술을 선택하세요. 다음 수호자가 그 원형을 계승합니다.";
    choices.replaceChildren(...order.map(key => {
      const item = document.createElement("li");
      item.textContent = skills[key].name + " → " + skills[key].newSkill;
      return item;
    }));
    reset.disabled = order.length === 0;
  }

  function choose(skill) {
    if (order.includes(skill)) return;
    order.push(skill);
    commit();
  }
  function showPreview(skill) {
    const next = order.includes(skill) ? null : skill;
    if (next === preview) return;
    preview = next;
    display();
  }
  let gesture;
  let suppressClick = false;
  for (const [index, button] of buttons.entries()) {
    button.addEventListener("pointerenter", event => { if (event.pointerType === "mouse" && !gesture) showPreview(button.dataset.skill); });
    button.addEventListener("focus", () => showPreview(button.dataset.skill));
    button.addEventListener("keydown", event => {
      const offset = event.key === "ArrowRight" ? 1 : event.key === "ArrowLeft" ? -1 : 0;
      if (!offset) return;
      event.preventDefault();
      buttons[(index + offset + buttons.length) % buttons.length].focus();
    });
    button.addEventListener("click", event => {
      if (!suppressClick || event.detail === 0) choose(button.dataset.skill);
    });
  }
  // Only capture deliberate sideways gestures. Vertical touch movement scrolls the page.
  fan.addEventListener("pointerdown", event => {
    if (!event.isPrimary || event.button !== 0) return;
    suppressClick = false;
    gesture = {id:event.pointerId, x:event.clientX, y:event.clientY, dragging:false};
  });
  fan.addEventListener("pointermove", event => {
    if (gesture?.id !== event.pointerId) return;
    const dx = event.clientX - gesture.x;
    const dy = event.clientY - gesture.y;
    if (!gesture.dragging) {
      if (Math.abs(dy) > 10 && Math.abs(dy) > Math.abs(dx)) { gesture = null; return; }
      if (Math.abs(dx) < 9) return;
      gesture.dragging = true;
      fan.setPointerCapture(event.pointerId);
      fan.toggleAttribute("data-sweeping", true);
    }
    const leaf = document.elementFromPoint(event.clientX, event.clientY)?.closest(".fan-leaf");
    gesture.skill = leaf?.dataset.skill;
    showPreview(gesture.skill || null);
  });
  function finishGesture(event) {
    if (gesture?.id !== event.pointerId) return;
    // Touch starts with implicit capture on the leaf. Its transfer bubbles through the fan.
    if (event.type === "lostpointercapture" && event.target !== fan) return;
    const {dragging, skill} = gesture;
    gesture = null;
    fan.removeAttribute("data-sweeping");
    if (!dragging) return;
    suppressClick = true;
    if (event.type === "pointerup" && skill && !order.includes(skill)) choose(skill);
    else showPreview(null);
  }
  for (const type of ["pointerup", "pointercancel", "lostpointercapture"]) fan.addEventListener(type, finishGesture);
  fan.addEventListener("pointerleave", () => { if (!gesture?.dragging) { gesture = null; showPreview(null); } });
  fan.addEventListener("focusout", event => { if (!fan.contains(event.relatedTarget)) showPreview(null); });
  reset.addEventListener("click", () => {
    order.length = 0;
    buttons[1].focus({preventScroll:true});
    commit();
  });
  display();
}

const index = document.querySelector(".chapter-index");
if (index) {
  const chapters = [...document.querySelectorAll(".chapter")];
  const links = [...index.querySelectorAll("a")];
  const desk = document.querySelector(".chapters");
  let turning;
  function turnLeaf(previous, backwards) {
    turning?.remove();
    if (!previous || matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    const leaf = document.createElement("div");
    leaf.className = "turning-leaf" + (backwards ? " backwards" : "");
    leaf.inert = true;
    leaf.setAttribute("aria-hidden", "true");
    const print = previous.cloneNode(true);
    print.removeAttribute("id");
    print.classList.remove("active-page");
    for (const item of print.querySelectorAll("[id]")) item.removeAttribute("id");
    leaf.append(print);
    desk.append(leaf);
    leaf.addEventListener("animationend", event => { if (event.target === leaf) leaf.remove(); });
    turning = leaf;
  }
  function openChapter() {
    const target = links.find(link => link.hash === location.hash)?.hash || "#story";
    const previous = chapters.find(chapter => chapter.classList.contains("active-page"));
    const next = target === "#credits" ? "#story" : target;
    if (previous && "#" + previous.id !== next) {
      turnLeaf(previous, chapters.indexOf(previous) > chapters.findIndex(chapter => "#" + chapter.id === next));
    }
    for (const link of links) {
      if (link.hash === target) link.setAttribute("aria-current", "location");
      else link.removeAttribute("aria-current");
    }
    for (const chapter of chapters) {
      const visible = "#" + chapter.id === target || (target === "#credits" && chapter.id === "story");
      chapter.hidden = !visible;
      chapter.classList.toggle("active-page", visible);
    }
  }
  // Reveal the target before the browser performs native anchor scrolling.
  function select(event) {
    const link = event.target.closest("a");
    if (!link || link.pathname !== location.pathname || !links.some(tab => tab.hash === link.hash) ||
        event.button !== 0 || event.ctrlKey || event.metaKey || event.altKey || event.shiftKey) return;
    event.preventDefault();
    if (location.hash !== link.hash) history.pushState(null, "", link.hash);
    openChapter();
    const target = link.hash === "#credits" ? document.getElementById("credits") : index;
    target.scrollIntoView({block:"start"});
  }
  document.addEventListener("click", select);
  window.addEventListener("hashchange", openChapter);
  window.addEventListener("popstate", openChapter);
  openChapter();
}

const ending = document.querySelector(".ending");
if (ending) {
  const leaf = ending.querySelector("div");
  leaf.className = "ending-leaf";
  leaf.id = "ending-page";
  const summary = ending.querySelector("summary");
  summary.setAttribute("aria-controls", leaf.id);
  const illustration = document.querySelector(".book-art");
  const spread = document.createElement("div");
  spread.className = "book-spread";
  illustration.before(spread);
  spread.append(illustration, leaf);
  function turnEnding() {
    leaf.inert = !ending.open;
    leaf.setAttribute("aria-hidden", String(!ending.open));
    summary.textContent = ending.open ? "그림으로 돌아가기" : "결말 보기";
  }
  ending.addEventListener("toggle", turnEnding);
  turnEnding();
}

const members = [...document.querySelectorAll(".member details")];
for (const details of members) {
  const mount = details.closest(".member");
  let swing;
  function rock(angle) {
    swing?.cancel();
    if (matchMedia("(prefers-reduced-motion: reduce)").matches) return;
    swing = mount.animate([0, angle, -angle * .4, angle * .12, 0].map(deg => ({
      transform: "rotate(" + deg + "deg)"
    })), {duration:780, easing:"ease-out"});
  }
  details.querySelector("summary").addEventListener("pointerenter", event => {
    if (event.pointerType !== "mouse") return;
    const bounds = mount.getBoundingClientRect();
    rock(event.clientX < bounds.left + bounds.width / 2 ? 2.1 : -2.1);
  });
  details.addEventListener("toggle", () => {
    if (details.open) {
      rock(-2.5);
      for (const other of members) if (other !== details) other.open = false;
    }
  });
}

const roll = document.getElementById("credits-roll");

if (roll) {
  const track = document.getElementById("credits-track");
  const play = document.getElementById("credits-play");
  const replay = document.getElementById("credits-replay");
  const motion = matchMedia("(prefers-reduced-motion: reduce)");
  let animation;
  let state = "idle";

  function setState(next) {
    state = next;
    play.textContent = next === "playing" ? "일시정지" : next === "paused" ? "이어 보기" : "크레딧 재생";
    play.setAttribute("aria-pressed", String(next === "playing"));
    roll.dataset.rolling = String(next === "playing" || next === "paused");
  }

  function start() {
    animation?.cancel();
    if (motion.matches) {
      setState("idle");
      roll.scrollTop = 0;
      roll.focus({preventScroll: true});
      return;
    }
    roll.scrollTop = 0;
    setState("playing");
    animation = track.animate([
      {transform: `translateY(${roll.clientHeight}px)`},
      {transform: "translateY(-100%)"}
    ], {duration: 28000, easing: "linear"});
    animation.onfinish = () => setState("idle");
  }

  play.addEventListener("click", () => {
    if (state === "playing") {
      animation.pause();
      setState("paused");
    } else if (state === "paused") {
      animation.play();
      setState("playing");
    } else start();
  });
  replay.addEventListener("click", start);
  motion.addEventListener("change", () => {
    if (motion.matches) {
      animation?.cancel();
      setState("idle");
    }
  });
}
