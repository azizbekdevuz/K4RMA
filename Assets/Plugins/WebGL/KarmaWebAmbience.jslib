mergeInto(LibraryManager.library, {
  $KarmaMusic: {
    audio: null,
    held: false,
    retry: null,
    gesture: null,
    clearRetry: function() {
      if (KarmaMusic.retry !== null) clearTimeout(KarmaMusic.retry);
      KarmaMusic.retry = null;
      if (KarmaMusic.gesture) {
        document.removeEventListener("keydown", KarmaMusic.gesture, true);
        document.removeEventListener("pointerdown", KarmaMusic.gesture, true);
        KarmaMusic.gesture = null;
      }
    },
    resume: function() {
      var audio = KarmaMusic.audio;
      if (!audio || KarmaMusic.held) return;
      audio.play().catch(function(error) {
        if (audio !== KarmaMusic.audio || error.name === "AbortError" || KarmaMusic.held) return;
        if (error.name === "NotAllowedError" && !KarmaMusic.gesture) {
          KarmaMusic.gesture = function() { KarmaMusic.clearRetry(); KarmaMusic.resume(); };
          document.addEventListener("keydown", KarmaMusic.gesture, true);
          document.addEventListener("pointerdown", KarmaMusic.gesture, true);
        }
      });
    },
    stop: function() {
      KarmaMusic.clearRetry();
      var audio = KarmaMusic.audio;
      if (audio) {
        audio.onerror = null;
        audio.pause();
        audio.removeAttribute("src");
        audio.load();
      }
      KarmaMusic.audio = null;
    }
  },
  KarmaMusicPlay__deps: ["$KarmaMusic"],
  KarmaMusicPlay: function(path, loop, volume, held) {
    KarmaMusic.stop();
    var canvas = Module["canvas"];
    var audio = canvas["k4rmaMusic"] || (canvas["k4rmaMusic"] = new Audio());
    KarmaMusic.audio = audio;
    KarmaMusic.held = !!held;
    audio.loop = !!loop;
    audio.volume = Math.min(1, Math.max(0, volume));
    audio.preload = "metadata";
    audio.src = UTF8ToString(path);
    audio.onerror = function() {
      if (KarmaMusic.audio !== audio || KarmaMusic.retry !== null) return;
      console.warn("K4RMA music stream interrupted", audio.error && audio.error.code);
      KarmaMusic.retry = setTimeout(function() {
        KarmaMusic.retry = null;
        if (KarmaMusic.audio !== audio) return;
        var at = audio.currentTime;
        audio.load();
        if (at > 0) audio.currentTime = at;
        KarmaMusic.resume();
      }, 3000);
    };
    if (!held) KarmaMusic.resume();
  },
  KarmaMusicMix__deps: ["$KarmaMusic"],
  KarmaMusicMix: function(volume, held) {
    var audio = KarmaMusic.audio;
    if (!audio) return;
    var level = Math.min(1, Math.max(0, volume));
    if (audio.volume !== level) audio.volume = level;
    if (KarmaMusic.held === !!held) return;
    KarmaMusic.held = !!held;
    if (held) audio.pause();
    else KarmaMusic.resume();
  },
  KarmaMusicActive__deps: ["$KarmaMusic"],
  KarmaMusicActive: function() {
    return KarmaMusic.audio && !KarmaMusic.audio.ended ? 1 : 0;
  },
  KarmaMusicStop__deps: ["$KarmaMusic"],
  KarmaMusicStop: function() { KarmaMusic.stop(); }
});
