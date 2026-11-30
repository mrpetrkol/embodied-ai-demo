mergeInto(LibraryManager.library, {
  EidosInitVoice: function () {
    if (typeof window === 'undefined') return;
    window.__eidosSpeechGen = window.__eidosSpeechGen || 0;
    window.__eidosVoices = window.__eidosVoices || [];
    if ('speechSynthesis' in window) {
      var refreshVoices = function () {
        try {
          var v = window.speechSynthesis.getVoices();
          if (v && v.length > 0) window.__eidosVoices = v;
        } catch (e) {}
      };
      refreshVoices();
      try {
        window.speechSynthesis.onvoiceschanged = refreshVoices;
      } catch (e) {}
    }
  },
  EidosSpeak: function (textPtr, emotionPtr, rate, pitch, volume, targetObjPtr, ttsUrlPtr, apiKeyPtr) {
    if (typeof window === 'undefined') return;
    var text = UTF8ToString(textPtr);
    var emotion = (UTF8ToString(emotionPtr) || 'neutral').toLowerCase();
    var targetObj = UTF8ToString(targetObjPtr);
    var ttsUrl = UTF8ToString(ttsUrlPtr);
    var apiKey = UTF8ToString(apiKeyPtr);

    function stopAllSpeech() {
      window.__eidosSpeechGen = (window.__eidosSpeechGen || 0) + 1;
      if (window.__eidosSynthTimer) {
        clearInterval(window.__eidosSynthTimer);
        window.__eidosSynthTimer = null;
      }
      if (window.__eidosPulseTimer) {
        clearInterval(window.__eidosPulseTimer);
        window.__eidosPulseTimer = null;
      }
      if (window.__eidosPauseTimer) {
        clearTimeout(window.__eidosPauseTimer);
        window.__eidosPauseTimer = null;
      }
      if (window.__eidosStartTimer) {
        clearTimeout(window.__eidosStartTimer);
        window.__eidosStartTimer = null;
      }
      if (window.__eidosWatchdogTimer) {
        clearTimeout(window.__eidosWatchdogTimer);
        window.__eidosWatchdogTimer = null;
      }
      if (window.__eidosVoiceWaitTimer) {
        clearTimeout(window.__eidosVoiceWaitTimer);
        window.__eidosVoiceWaitTimer = null;
      }
      if (window.__eidosTtsAbort) {
        try { window.__eidosTtsAbort.abort(); } catch (e) {}
        window.__eidosTtsAbort = null;
      }
      if (window.__eidosAudioEl) {
        try {
          window.__eidosAudioEl.pause();
          window.__eidosAudioEl.src = '';
        } catch (e) {}
        window.__eidosAudioEl = null;
      }
      if (window.__eidosAudioUrl) {
        try { URL.revokeObjectURL(window.__eidosAudioUrl); } catch (e) {}
        window.__eidosAudioUrl = null;
      }
      if ('speechSynthesis' in window) {
        try { window.speechSynthesis.cancel(); } catch (e) {}
      }
    }

    stopAllSpeech();
    var gen = window.__eidosSpeechGen;

    var profiles = {
      surprised: {
        pauseMs: 90,
        pitchContour: [0.16, 0.08, 0.14, 0.05],
        rateContour: [0.08, 0.03, 0.06, 0.0],
        wave: 'triangle',
        scale: [1.0, 1.26, 1.498, 1.682, 1.888, 2.0],
        instructions: 'Speak with genuine astonishment, bright wide-eyed excitement, and lively amazed inflection.'
      },
      joyful: {
        pauseMs: 110,
        pitchContour: [0.08, 0.14, 0.04, 0.11],
        rateContour: [0.04, 0.07, 0.0, 0.05],
        wave: 'triangle',
        scale: [1.0, 1.122, 1.26, 1.498, 1.682, 2.0],
        instructions: 'Speak warmly, enthusiastically, and cheerfully with upbeat smiling energy.'
      },
      curious: {
        pauseMs: 165,
        pitchContour: [0.03, 0.09, 0.02, 0.11],
        rateContour: [0.02, 0.04, -0.02, 0.03],
        wave: 'triangle',
        scale: [1.0, 1.122, 1.26, 1.335, 1.498, 1.682],
        instructions: 'Speak with an engaged, articulate, inquisitive tone like an enthusiastic researcher explaining an idea.'
      },
      empathetic: {
        pauseMs: 330,
        pitchContour: [0.04, -0.04, -0.02, -0.07],
        rateContour: [-0.04, -0.02, -0.05, -0.06],
        wave: 'sine',
        scale: [1.0, 1.059, 1.189, 1.335, 1.498],
        instructions: 'Speak softly, gently, and warmly with compassionate, calm, unhurried pacing.'
      },
      thoughtful: {
        pauseMs: 380,
        pitchContour: [-0.03, 0.04, -0.06, -0.09],
        rateContour: [-0.05, 0.01, -0.05, -0.07],
        wave: 'sine',
        scale: [1.0, 1.122, 1.189, 1.335, 1.498],
        instructions: 'Speak slowly and reflectively with a calm, analytical, contemplative tone and natural pauses.'
      },
      skeptical: {
        pauseMs: 280,
        pitchContour: [-0.08, -0.02, -0.09, 0.12],
        rateContour: [-0.07, 0.04, -0.05, -0.02],
        wave: 'sawtooth',
        scale: [1.0, 1.059, 1.189, 1.26, 1.414],
        instructions: 'Speak with a dry, questioning, slightly ironic tone and measured skeptical cadence.'
      },
      neutral: {
        pauseMs: 180,
        pitchContour: [0.03, -0.02, 0.02, -0.04],
        rateContour: [0.0, 0.02, -0.02, 0.0],
        wave: 'triangle',
        scale: [1.0, 1.122, 1.26, 1.335, 1.498],
        instructions: 'Speak clearly, naturally, and warmly with conversational pacing.'
      }
    };
    var prof = profiles[emotion] || profiles.neutral;

    function notifyPulse() {
      if (gen !== window.__eidosSpeechGen) return;
      if (typeof SendMessage === 'function' && targetObj) {
        SendMessage(targetObj, 'OnExternalSpeechPulse', '');
      }
    }

    function notifyProgress(charOffset) {
      if (gen !== window.__eidosSpeechGen) return;
      if (typeof SendMessage === 'function' && targetObj) {
        SendMessage(targetObj, 'OnExternalSpeechProgress', String(Math.max(0, Math.floor(charOffset))));
      }
    }

    function notifyEnded() {
      if (gen !== window.__eidosSpeechGen) return;
      if (window.__eidosPulseTimer) {
        clearInterval(window.__eidosPulseTimer);
        window.__eidosPulseTimer = null;
      }
      if (window.__eidosWatchdogTimer) {
        clearTimeout(window.__eidosWatchdogTimer);
        window.__eidosWatchdogTimer = null;
      }
      if (typeof SendMessage === 'function' && targetObj) {
        SendMessage(targetObj, 'OnExternalSpeechEnded', '');
      }
    }

    function notifyAutoplayBlocked() {
      if (gen !== window.__eidosSpeechGen) return;
      stopAllSpeech();
      if (window.__eidosDom && typeof window.__eidosDom.showAudioPrompt === 'function') {
        window.__eidosDom.showAudioPrompt();
      }
      if (typeof SendMessage === 'function' && targetObj) {
        SendMessage(targetObj, 'OnExternalSpeechBlocked', '');
      }
    }

    function hidePromptIfShown() {
      if (window.__eidosDom && typeof window.__eidosDom.hideAudioPrompt === 'function') {
        window.__eidosDom.hideAudioPrompt();
      }
    }

    function splitClausesWithOffsets(phrase) {
      var chunks = [];
      var start = 0;
      var len = phrase.length;
      for (var i = 0; i < len; i++) {
        var ch = phrase.charAt(i);
        var next = i + 1 < len ? phrase.charAt(i + 1) : '';
        var span = i - start + 1;
        var isHard = (ch === '.' || ch === '!' || ch === '?') && (next === '' || next === ' ' || next === '\n');
        var isMid = (ch === ';' || ch === '\u2014') && span >= 16;
        var isSoft = (ch === ',' || ch === ':') && span >= 46 && next === ' ';
        if (isHard || isMid || isSoft) {
          var sub = phrase.slice(start, i + 1);
          var leadSpaces = sub.length - sub.replace(/^\s+/, '').length;
          var trimmed = sub.trim();
          if (trimmed.length > 0) {
            chunks.push({
              text: trimmed,
              startChar: start + leadSpaces,
              pauseScale: isHard ? 1.15 : (isMid ? 0.85 : 0.55)
            });
          }
          start = i + 1;
        }
      }
      if (start < len) {
        var tail = phrase.slice(start);
        var tailLead = tail.length - tail.replace(/^\s+/, '').length;
        var tailTrim = tail.trim();
        if (tailTrim.length > 0) {
          chunks.push({ text: tailTrim, startChar: start + tailLead, pauseScale: 1.0 });
        }
      }
      if (chunks.length === 0 && phrase.trim().length > 0) {
        chunks.push({ text: phrase.trim(), startChar: 0, pauseScale: 1.0 });
      }
      return chunks;
    }

    function pickBestVoice(voices) {
      var best = null;
      var bestScore = -9999;
      for (var i = 0; i < voices.length; i++) {
        var v = voices[i];
        var lang = (v.lang || '').toLowerCase();
        var name = (v.name || '');
        var lname = name.toLowerCase();
        if (lang.indexOf('en') !== 0 && lname.indexOf('english') < 0) continue;

        var score = 0;
        if (lname.indexOf('natural') >= 0 || lname.indexOf('neural') >= 0 || lname.indexOf('online') >= 0) score += 130;
        if (lname.indexOf('enhanced') >= 0 || lname.indexOf('premium') >= 0 || lname.indexOf('siri') >= 0) score += 110;
        if (lname.indexOf('google us english') >= 0 || lname.indexOf('google uk english') >= 0) score += 105;
        else if (lname.indexOf('google') >= 0) score += 85;
        if (
          lname.indexOf('aria') >= 0 || lname.indexOf('jenny') >= 0 || lname.indexOf('guy') >= 0 ||
          lname.indexOf('samantha') >= 0 || lname.indexOf('daniel') >= 0 || lname.indexOf('ava') >= 0 ||
          lname.indexOf('karen') >= 0 || lname.indexOf('moira') >= 0 || lname.indexOf('serena') >= 0
        ) score += 75;
        if (v.localService === false) score += 25;
        if (lang === 'en-us' || lang === 'en_us') score += 38;
        else if (lang === 'en-gb' || lang === 'en_gb') score += 30;
        else if (lang === 'en-au' || lang === 'en-ca') score += 18;
        if (name.indexOf('+') < 0) score += 22;
        else score -= 40;
        if (
          lname.indexOf('caribbean') >= 0 || lname.indexOf('scotland') >= 0 || lname.indexOf('lancaster') >= 0 ||
          lname.indexOf('demonic') >= 0 || lname.indexOf('half-life') >= 0 || lname.indexOf('whisper') >= 0 ||
          lname.indexOf('croak') >= 0 || lname.indexOf('klatt') >= 0 || lname.indexOf('latin as english') >= 0
        ) score -= 180;

        if (score > bestScore) {
          bestScore = score;
          best = v;
        }
      }
      return best;
    }

    function playFallbackChimes(phrase, r, p, vol) {
      try {
        var AudioCtx = window.AudioContext || window.webkitAudioContext;
        if (!AudioCtx) {
          notifyEnded();
          return;
        }
        if (!window.__eidosAudioCtx) window.__eidosAudioCtx = new AudioCtx();
        var ctx = window.__eidosAudioCtx;
        if (ctx.state === 'suspended') ctx.resume();
        var words = phrase.split(/\s+/).filter(Boolean);
        var maxNotes = Math.min(words.length, 28);
        var stepMs = Math.max(85, Math.round(148 / Math.max(0.7, r)));
        var idx = 0;
        var baseFreq = 205 * Math.max(0.65, Math.min(1.55, p));
        var scale = prof.scale;
        window.__eidosSynthTimer = setInterval(function () {
          if (gen !== window.__eidosSpeechGen) {
            clearInterval(window.__eidosSynthTimer);
            window.__eidosSynthTimer = null;
            return;
          }
          if (idx >= maxNotes) {
            clearInterval(window.__eidosSynthTimer);
            window.__eidosSynthTimer = null;
            notifyEnded();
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
          osc.type = prof.wave;
          osc.frequency.setValueAtTime(freq, now);
          osc.frequency.exponentialRampToValueAtTime(freq * (hash % 2 === 0 ? 1.05 : 0.95), now + 0.09);
          filter.type = 'bandpass';
          filter.frequency.setValueAtTime(freq * 2.1, now);
          filter.Q.setValueAtTime(2.6, now);
          var peak = 0.068 * Math.max(0.5, Math.min(1.0, vol));
          gain.gain.setValueAtTime(0.0001, now);
          gain.gain.linearRampToValueAtTime(peak, now + 0.018);
          gain.gain.exponentialRampToValueAtTime(0.0001, now + 0.11);
          osc.connect(filter);
          filter.connect(gain);
          gain.connect(ctx.destination);
          osc.start(now);
          osc.stop(now + 0.12);
          notifyProgress(Math.floor((idx / Math.max(1, maxNotes)) * phrase.length));
          notifyPulse();
          idx++;
        }, stepMs);
      } catch (e) {
        notifyEnded();
      }
    }

    function readVoices() {
      var voices = [];
      try {
        voices = window.speechSynthesis.getVoices();
      } catch (e) {}
      if ((!voices || voices.length === 0) && window.__eidosVoices && window.__eidosVoices.length > 0) {
        voices = window.__eidosVoices;
      }
      return voices || [];
    }

    function startWebSpeechWithVoices(voices) {
      if (gen !== window.__eidosSpeechGen) return;
      var picked = voices && voices.length > 0 ? pickBestVoice(voices) : null;
      var chunks = splitClausesWithOffsets(text);
      var chunkIdx = 0;

      function speakNextChunk() {
        if (gen !== window.__eidosSpeechGen) return;
        if (chunkIdx >= chunks.length) {
          notifyEnded();
          return;
        }
        var ch = chunks[chunkIdx];
        var utter = new SpeechSynthesisUtterance(ch.text);
        utter.lang = picked && picked.lang ? picked.lang : 'en-US';
        if (picked) utter.voice = picked;

        var contourP = prof.pitchContour[chunkIdx % prof.pitchContour.length];
        var contourR = prof.rateContour[chunkIdx % prof.rateContour.length];
        var endChar = ch.text.charAt(ch.text.length - 1);
        var punctPitch = endChar === '?' ? 0.16 : (endChar === '!' ? 0.13 : 0.0);
        var punctRate = endChar === '!' ? 0.05 : 0.0;

        var finalRate = Math.max(0.68, Math.min(1.48, rate + contourR + punctRate));
        var finalPitch = Math.max(0.55, Math.min(1.75, pitch + contourP + punctPitch));
        utter.rate = finalRate;
        utter.pitch = finalPitch;
        utter.volume = Math.max(0.50, Math.min(1.0, volume));

        var sawStart = false;
        var sawBoundary = false;
        var chunkStartMs = Date.now();

        utter.onstart = function () {
          if (gen !== window.__eidosSpeechGen) return;
          sawStart = true;
          hidePromptIfShown();
          if (window.__eidosWatchdogTimer) {
            clearTimeout(window.__eidosWatchdogTimer);
            window.__eidosWatchdogTimer = null;
          }
          chunkStartMs = Date.now();
          notifyProgress(ch.startChar);
          notifyPulse();
          if (window.__eidosPulseTimer) clearInterval(window.__eidosPulseTimer);
          window.__eidosPulseTimer = setInterval(function () {
            if (gen !== window.__eidosSpeechGen) {
              clearInterval(window.__eidosPulseTimer);
              window.__eidosPulseTimer = null;
              return;
            }
            if (!sawBoundary) {
              var elapsedSec = (Date.now() - chunkStartMs) / 1000.0;
              var estChars = Math.min(ch.text.length - 1, Math.floor(elapsedSec * 13.5 * finalRate));
              notifyProgress(ch.startChar + Math.max(0, estChars));
            }
            notifyPulse();
          }, 160);
        };

        utter.onboundary = function (ev) {
          if (gen !== window.__eidosSpeechGen) return;
          sawBoundary = true;
          var idx = ev && typeof ev.charIndex === 'number' ? ev.charIndex : 0;
          notifyProgress(ch.startChar + idx);
          notifyPulse();
        };

        utter.onend = function () {
          if (gen !== window.__eidosSpeechGen) return;
          if (window.__eidosWatchdogTimer) {
            clearTimeout(window.__eidosWatchdogTimer);
            window.__eidosWatchdogTimer = null;
          }
          if (window.__eidosPulseTimer) {
            clearInterval(window.__eidosPulseTimer);
            window.__eidosPulseTimer = null;
          }
          notifyProgress(ch.startChar + ch.text.length);
          chunkIdx++;
          if (chunkIdx >= chunks.length) {
            notifyEnded();
          } else {
            var waitMs = Math.max(35, Math.round(prof.pauseMs * ch.pauseScale));
            window.__eidosPauseTimer = setTimeout(speakNextChunk, waitMs);
          }
        };

        utter.onerror = function (ev) {
          if (gen !== window.__eidosSpeechGen) return;
          if (window.__eidosWatchdogTimer) {
            clearTimeout(window.__eidosWatchdogTimer);
            window.__eidosWatchdogTimer = null;
          }
          if (window.__eidosPulseTimer) {
            clearInterval(window.__eidosPulseTimer);
            window.__eidosPulseTimer = null;
          }
          var errKind = ev && ev.error ? ev.error : '';
          if (errKind === 'canceled' || errKind === 'interrupted') return;
          if (errKind === 'not-allowed') {
            notifyAutoplayBlocked();
            return;
          }
          playFallbackChimes(text.slice(ch.startChar), rate, pitch, volume);
        };

        if (chunkIdx === 0) {
          window.__eidosWatchdogTimer = setTimeout(function () {
            if (gen !== window.__eidosSpeechGen || sawStart) return;
            var hasActivation = navigator.userActivation ? !!navigator.userActivation.hasBeenActive : true;
            if (!hasActivation) {
              notifyAutoplayBlocked();
            }
          }, 950);
        }

        try {
          window.speechSynthesis.speak(utter);
        } catch (e) {
          playFallbackChimes(text.slice(ch.startChar), rate, pitch, volume);
        }
      }

      window.__eidosStartTimer = setTimeout(speakNextChunk, 45);
    }

    function speakWithWebSpeech() {
      if (gen !== window.__eidosSpeechGen) return;
      if (!('speechSynthesis' in window)) {
        playFallbackChimes(text, rate, pitch, volume);
        return;
      }
      var voices = readVoices();
      if (voices.length > 0) {
        startWebSpeechWithVoices(voices);
        return;
      }
      var started = false;
      var finishWait = function () {
        if (started || gen !== window.__eidosSpeechGen) return;
        started = true;
        if (window.__eidosVoiceWaitTimer) {
          clearTimeout(window.__eidosVoiceWaitTimer);
          window.__eidosVoiceWaitTimer = null;
        }
        startWebSpeechWithVoices(readVoices());
      };
      try {
        window.speechSynthesis.onvoiceschanged = function () {
          var v = window.speechSynthesis.getVoices();
          if (v && v.length > 0) window.__eidosVoices = v;
          finishWait();
        };
      } catch (e) {}
      window.__eidosVoiceWaitTimer = setTimeout(finishWait, 550);
    }

    function speakWithOpenAiTts() {
      if (typeof fetch !== 'function' || typeof AbortController !== 'function') {
        speakWithWebSpeech();
        return;
      }
      var ctrl = new AbortController();
      window.__eidosTtsAbort = ctrl;
      fetch(ttsUrl, {
        method: 'POST',
        headers: {
          'Authorization': 'Bearer ' + apiKey,
          'Content-Type': 'application/json'
        },
        body: JSON.stringify({
          model: 'gpt-4o-mini-tts',
          voice: 'coral',
          input: text,
          instructions: prof.instructions,
          response_format: 'mp3'
        }),
        signal: ctrl.signal
      }).then(function (res) {
        if (gen !== window.__eidosSpeechGen) return null;
        if (!res || !res.ok) throw new Error('tts_http_' + (res ? res.status : 0));
        return res.blob();
      }).then(function (blob) {
        if (!blob || gen !== window.__eidosSpeechGen) return;
        var objUrl = URL.createObjectURL(blob);
        window.__eidosAudioUrl = objUrl;
        var audio = new Audio(objUrl);
        window.__eidosAudioEl = audio;
        audio.volume = Math.max(0.55, Math.min(1.0, volume));

        audio.onplay = function () {
          if (gen !== window.__eidosSpeechGen) return;
          hidePromptIfShown();
          notifyPulse();
          if (window.__eidosPulseTimer) clearInterval(window.__eidosPulseTimer);
          window.__eidosPulseTimer = setInterval(function () {
            if (gen !== window.__eidosSpeechGen || !window.__eidosAudioEl) {
              clearInterval(window.__eidosPulseTimer);
              window.__eidosPulseTimer = null;
              return;
            }
            var dur = audio.duration;
            if (dur && isFinite(dur) && dur > 0.05) {
              notifyProgress(Math.floor((audio.currentTime / dur) * text.length));
            }
            notifyPulse();
          }, 125);
        };

        audio.onended = function () {
          if (gen !== window.__eidosSpeechGen) return;
          notifyProgress(text.length);
          if (window.__eidosAudioUrl) {
            try { URL.revokeObjectURL(window.__eidosAudioUrl); } catch (e) {}
            window.__eidosAudioUrl = null;
          }
          window.__eidosAudioEl = null;
          notifyEnded();
        };

        audio.onerror = function () {
          if (gen !== window.__eidosSpeechGen) return;
          speakWithWebSpeech();
        };

        var playPromise = audio.play();
        if (playPromise && typeof playPromise.catch === 'function') {
          playPromise.catch(function (err) {
            if (gen !== window.__eidosSpeechGen) return;
            if (err && err.name === 'NotAllowedError') {
              notifyAutoplayBlocked();
              return;
            }
            speakWithWebSpeech();
          });
        }
      }).catch(function () {
        if (gen !== window.__eidosSpeechGen) return;
        speakWithWebSpeech();
      });
    }

    if (ttsUrl && apiKey && text.length >= 4) {
      speakWithOpenAiTts();
    } else {
      speakWithWebSpeech();
    }
  },
  EidosStopSpeech: function () {
    if (typeof window === 'undefined') return;
    window.__eidosSpeechGen = (window.__eidosSpeechGen || 0) + 1;
    if (window.__eidosSynthTimer) {
      clearInterval(window.__eidosSynthTimer);
      window.__eidosSynthTimer = null;
    }
    if (window.__eidosPulseTimer) {
      clearInterval(window.__eidosPulseTimer);
      window.__eidosPulseTimer = null;
    }
    if (window.__eidosPauseTimer) {
      clearTimeout(window.__eidosPauseTimer);
      window.__eidosPauseTimer = null;
    }
    if (window.__eidosStartTimer) {
      clearTimeout(window.__eidosStartTimer);
      window.__eidosStartTimer = null;
    }
    if (window.__eidosWatchdogTimer) {
      clearTimeout(window.__eidosWatchdogTimer);
      window.__eidosWatchdogTimer = null;
    }
    if (window.__eidosVoiceWaitTimer) {
      clearTimeout(window.__eidosVoiceWaitTimer);
      window.__eidosVoiceWaitTimer = null;
    }
    if (window.__eidosTtsAbort) {
      try { window.__eidosTtsAbort.abort(); } catch (e) {}
      window.__eidosTtsAbort = null;
    }
    if (window.__eidosAudioEl) {
      try {
        window.__eidosAudioEl.pause();
        window.__eidosAudioEl.src = '';
      } catch (e) {}
      window.__eidosAudioEl = null;
    }
    if (window.__eidosAudioUrl) {
      try { URL.revokeObjectURL(window.__eidosAudioUrl); } catch (e) {}
      window.__eidosAudioUrl = null;
    }
    if ('speechSynthesis' in window) {
      try { window.speechSynthesis.cancel(); } catch (e) {}
    }
  },
  EidosHideAudioPrompt: function () {
    if (typeof window === 'undefined' || !window.__eidosDom) return;
    if (typeof window.__eidosDom.hideAudioPrompt === 'function') {
      window.__eidosDom.hideAudioPrompt();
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
