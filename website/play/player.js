const canvas = document.querySelector("#unity");
const player = document.querySelector("#player");
const cover = document.querySelector("#cover");
const launch = document.querySelector("#launch");
const progress = document.querySelector("#progress");
const status = document.querySelector("#status");
const fullscreen = document.querySelector("#fullscreen");
const pause = document.querySelector("#pause");
let instance;
let nativeFullscreen = false;
let leavingThroughButton = false;
let lockedEscape = false;
let manifestRequest;

function getManifest() {
  manifestRequest ??= fetch("build.json", {cache: "no-cache"}).then(response => {
    if (!response.ok) throw new Error("Web release manifest unavailable");
    return response.json();
  }).catch(error => {
    manifestRequest = undefined;
    throw error;
  });
  return manifestRequest;
}


function requestPause() {
  if (!instance) return;
  canvas.focus({preventScroll: true});
  instance.SendMessage("K4RMA Game", "WebPause");
}

function syncFullscreen() {
  const expanded = nativeFullscreen || player.hasAttribute("data-expanded");
  fullscreen.textContent = expanded ? "전체 화면 닫기" : "전체 화면";
  fullscreen.setAttribute("aria-pressed", String(expanded));
}

function setExpanded(expanded) {
  player.toggleAttribute("data-expanded", expanded);
  document.body.classList.toggle("game-expanded", expanded);
  syncFullscreen();
}

// Warm the desktop launcher first. The Play gesture starts the two large transfers.
const warmed = new Set();
function preload(url, as) {
  if (warmed.has(url)) return;
  const link = document.createElement("link");
  link.rel = "preload";
  link.as = as;
  if (as === "fetch") link.crossOrigin = "anonymous";
  link.href = url;
  warmed.add(url);
  document.head.append(link);
}

function loadScript(src) {
  return new Promise((resolve, reject) => {
    const script = document.createElement("script");
    script.src = src;
    script.onload = resolve;
    script.onerror = () => { script.remove(); reject(new Error("Unity loader unavailable")); };
    document.head.append(script);
  });
}

function resetPlayer(message, retry = false) {
  player.dataset.phase = "ready";
  instance = undefined;
  setExpanded(false);
  cover.hidden = false;
  canvas.hidden = true;
  fullscreen.hidden = true;
  pause.hidden = true;
  progress.hidden = true;
  status.textContent = message;
  launch.hidden = false;
  launch.disabled = false;
  launch.textContent = retry ? "다시 시도" : "게임 시작";
}

// Unlock the reusable music element in the same user gesture that launches Unity.
function unlockMusic() {
  const music = canvas.k4rmaMusic ??= new Audio();
  music.src = "data:audio/wav;base64,UklGRsQAAABXQVZFZm10IBAAAAABAAEAQB8AAIA+AAACABAAZGF0YaAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
  const silence = music.src;
  music.play().then(() => { if (music.src === silence) music.pause(); }).catch(() => {});
}

async function start() {
  unlockMusic();
  player.dataset.phase = "loading";
  launch.disabled = true;
  launch.hidden = true;
  progress.hidden = false;
  progress.value = 0;
  progress.parentElement.style.setProperty("--loaded", "0%");
  status.textContent = "게임 파일을 확인하고 있습니다.";
  try {
    const {loaderUrl, sizeMB, totalMB, ...config} = await getManifest();
    // Unity issues its own fetches. WebKit downloads fetch preloads a second time.
    if (/Firefox\/|Chrom(?:e|ium)\//.test(navigator.userAgent)) {
      preload(config.dataUrl, "fetch");
      preload(config.codeUrl, "fetch");
    }
    if (!window.createUnityInstance) await loadScript(loaderUrl);
    status.textContent = sizeMB ? `게임을 불러오는 중 · 약 ${sizeMB} MB` : "게임을 불러오는 중";
    canvas.hidden = false;
    instance = await window.createUnityInstance(canvas, {
      ...config,
      fullscreenElementID: player.id,
      devicePixelRatio: Math.min(window.devicePixelRatio || 1, 1.75)
    }, value => {
      progress.value = value;
      progress.parentElement.style.setProperty("--loaded", (progress.position * 100) + "%");
      if (value >= 0.99) status.textContent = "게임을 시작하고 있습니다.";
    });
    instance.Module.onQuit = () => resetPlayer("게임을 종료했습니다.");
    player.dataset.phase = "playing";
    cover.hidden = true;
    fullscreen.hidden = false;
    pause.hidden = false;
    canvas.focus({preventScroll: true});
  } catch (error) {
    console.error(error);
    resetPlayer("게임을 열 수 없습니다. 네트워크 연결과 WebGL 2 지원을 확인한 뒤 다시 시도하세요.", true);
  }
}

const mobileDevice = navigator.userAgentData?.mobile === true
  || /Android|iPhone|iPad|iPod|IEMobile/i.test(navigator.userAgent)
  || (navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1);

if (mobileDevice) {
  launch.hidden = true;
  launch.disabled = true;
  status.textContent = "죄송합니다. 이 게임은 키보드가 연결된 노트북과 데스크톱에서만 플레이할 수 있습니다.";
} else {
  launch.addEventListener("click", start);
  getManifest().then(({loaderUrl, sizeMB, totalMB}) => {
    preload(loaderUrl, "script");
    if (!launch.disabled && sizeMB) {
      status.textContent = totalMB > sizeMB
        ? `첫 실행 약 ${sizeMB} MB · 이후 전투 데이터는 플레이 중 내려받습니다.`
        : `첫 실행 시 약 ${sizeMB} MB를 내려받습니다.`;
    }
  }).catch(() => {});
}
pause.addEventListener("click", requestPause);
fullscreen.addEventListener("click", async () => {
  if (document.fullscreenElement === player) {
    leavingThroughButton = true;
    try { await document.exitFullscreen(); }
    catch { leavingThroughButton = false; }
  } else if (player.hasAttribute("data-expanded")) {
    setExpanded(false);
  } else if (player.requestFullscreen && navigator.keyboard?.lock) {
    try {
      await player.requestFullscreen();
      await navigator.keyboard.lock(["Escape"]);
      if (document.fullscreenElement === player) lockedEscape = true;
      else navigator.keyboard.unlock();
    } catch {
      setExpanded(true);
      if (document.fullscreenElement === player) {
        leavingThroughButton = true;
        try { await document.exitFullscreen(); }
        catch { leavingThroughButton = false; }
      }
    }
  } else {
    setExpanded(true);
  }
  canvas.focus({preventScroll: true});
});
document.addEventListener("fullscreenchange", () => {
  const wasNative = nativeFullscreen;
  nativeFullscreen = document.fullscreenElement === player;
  if (wasNative && !nativeFullscreen) {
    if (!leavingThroughButton && !lockedEscape) requestPause();
    if (lockedEscape) navigator.keyboard.unlock();
    lockedEscape = false;
    leavingThroughButton = false;
  }
  syncFullscreen();
});
// The viewport mode keeps Escape available to Unity. In native fullscreen, the
// browser may take Escape first. Suppress duplicate game input where it bubbles.
window.addEventListener("keydown", event => {
  if (nativeFullscreen && !lockedEscape && event.isTrusted && event.code === "Escape") event.stopImmediatePropagation();
}, true);
