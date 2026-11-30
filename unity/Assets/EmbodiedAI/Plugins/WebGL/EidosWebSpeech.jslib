mergeInto(LibraryManager.library, {
  EidosInitVoice: function () {
    if (typeof window === 'undefined') return;
    if ('speechSynthesis' in window) {
      try { window.speechSynthesis.getVoices(); } catch (e) {}
    }
  },
  EidosSpeak: function (textPtr, rate, pitch, targetObjPtr) {
    if (typeof window === 'undefined') return;
    var text = UTF8ToString(textPtr);
    var targetObj = UTF8ToString(targetObjPtr);

    function playFallbackChimes(phrase, r, p) {
      try {
        var AudioCtx = window.AudioContext || window.webkitAudioContext;
        if (!AudioCtx) return;
        if (!window.__eidosAudioCtx) window.__eidosAudioCtx = new AudioCtx();
        var ctx = window.__eidosAudioCtx;
        if (ctx.state === 'suspended') ctx.resume();
        if (window.__eidosSynthTimer) clearInterval(window.__eidosSynthTimer);
        var words = phrase.split(/\s+/).filter(Boolean);
        var maxNotes = Math.min(words.length, 26);
        var stepMs = Math.max(95, Math.round(145 / Math.max(0.7, r)));
        var idx = 0;
        var baseFreq = 210 * Math.max(0.8, Math.min(1.25, p));
        var scale = [1.0, 1.122, 1.26, 1.335, 1.498, 1.682];
        window.__eidosSynthTimer = setInterval(function () {
          if (idx >= maxNotes) {
            clearInterval(window.__eidosSynthTimer);
            window.__eidosSynthTimer = null;
            if (typeof SendMessage === 'function' && targetObj) SendMessage(targetObj, 'OnExternalSpeechEnded', '');
            return;
          }
          var w = words[idx];
          var hash = 0;
          for (var c = 0; c < w.length; c++) hash = (hash * 31 + w.charCodeAt(c)) % 97;
          var freq = baseFreq * scale[hash % scale.length];
          var now = ctx.currentTime;
          var osc = ctx.createOscillator();
          var filter = ctx.createBiquadFilter();
          var gain = ctx.createGain();
          osc.type = 'triangle';
          osc.frequency.setValueAtTime(freq, now);
          osc.frequency.exponentialRampToValueAtTime(freq * (hash % 2 === 0 ? 1.04 : 0.96), now + 0.09);
          filter.type = 'bandpass';
          filter.frequency.setValueAtTime(freq * 2.2, now);
          filter.Q.setValueAtTime(2.4, now);
          gain.gain.setValueAtTime(0.0001, now);
          gain.gain.linearRampToValueAtTime(0.075, now + 0.018);
          gain.gain.exponentialRampToValueAtTime(0.0001, now + 0.11);
          osc.connect(filter);
          filter.connect(gain);
          gain.connect(ctx.destination);
          osc.start(now);
          osc.stop(now + 0.12);
          if (typeof SendMessage === 'function' && targetObj) SendMessage(targetObj, 'OnExternalSpeechPulse', '');
          idx++;
        }, stepMs);
      } catch (e) {}
    }

    if (window.__eidosSynthTimer) {
      clearInterval(window.__eidosSynthTimer);
      window.__eidosSynthTimer = null;
    }

    if ('speechSynthesis' in window) {
      try {
        window.speechSynthesis.cancel();
        var voices = window.speechSynthesis.getVoices();
        if (voices && voices.length > 0) {
          var utter = new SpeechSynthesisUtterance(text);
          utter.lang = 'en-US';
          utter.rate = Math.max(0.65, Math.min(1.45, rate));
          utter.pitch = Math.max(0.7, Math.min(1.35, pitch));
          var picked = null;
          for (var i = 0; i < voices.length; i++) {
            var v = voices[i];
            if (v.lang && v.lang.toLowerCase().indexOf('en') === 0) {
              if (!picked) picked = v;
              if (v.name && (v.name.indexOf('Google') >= 0 || v.name.indexOf('Natural') >= 0 || v.name.indexOf('Samantha') >= 0)) {
                picked = v;
                break;
              }
            }
          }
          if (picked) utter.voice = picked;
          var fallbackTriggered = false;
          utter.onboundary = function () {
            if (typeof SendMessage === 'function' && targetObj) SendMessage(targetObj, 'OnExternalSpeechPulse', '');
          };
          utter.onend = function () {
            if (typeof SendMessage === 'function' && targetObj) SendMessage(targetObj, 'OnExternalSpeechEnded', '');
          };
          utter.onerror = function () {
            if (!fallbackTriggered) {
              fallbackTriggered = true;
              playFallbackChimes(text, rate, pitch);
            }
          };
          window.speechSynthesis.speak(utter);
          return;
        }
      } catch (e) {}
    }

    playFallbackChimes(text, rate, pitch);
  },
  EidosStopSpeech: function () {
    if (typeof window === 'undefined') return;
    if (window.__eidosSynthTimer) {
      clearInterval(window.__eidosSynthTimer);
      window.__eidosSynthTimer = null;
    }
    if ('speechSynthesis' in window) {
      try { window.speechSynthesis.cancel(); } catch (e) {}
    }
  },
  EidosOpenByokModal: function (endpointPtr, modelPtr, keyPtr) {
    if (typeof window === 'undefined' || !window.__eidosDom) return;
    window.__eidosDom.openByok(UTF8ToString(endpointPtr), UTF8ToString(modelPtr), UTF8ToString(keyPtr));
  },
  EidosCloseByokModal: function () {
    if (typeof window === 'undefined' || !window.__eidosDom) return;
    window.__eidosDom.closeByok();
  },
  EidosOpenDomField: function (fieldIdPtr, valuePtr, placeholderPtr, xPct, yPct, wPct, hPct, submitOnEnter) {
    if (typeof window === 'undefined' || !window.__eidosDom) return;
    window.__eidosDom.openField(
      UTF8ToString(fieldIdPtr),
      UTF8ToString(valuePtr),
      UTF8ToString(placeholderPtr),
      xPct, yPct, wPct, hPct,
      submitOnEnter !== 0
    );
  },
  EidosCloseDomField: function () {
    if (typeof window === 'undefined' || !window.__eidosDom) return;
    window.__eidosDom.closeField();
  }
});
