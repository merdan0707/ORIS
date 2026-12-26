// Звуковой движок партии: короткий синтез WebAudio, без внешних ассетов.
// Каждый вызов соответствует видимому событию на поле или в панели действий.
window.metroAudio = (function () {
    let ctx = null, master = null, enabled = true, unlocked = false;

    function ensure() {
        if (ctx) return ctx;
        const AC = window.AudioContext || window.webkitAudioContext;
        if (!AC) return null;
        ctx = new AC();
        master = ctx.createGain();
        master.gain.value = 0.22;
        master.connect(ctx.destination);
        return ctx;
    }

    function unlock() {
        const c = ensure();
        if (c && c.state === "suspended") c.resume();
        unlocked = true;
    }

    function tone(freq, dur, type, gain, slideTo, delay) {
        const c = ensure(); if (!c || !enabled) return;
        const t0 = c.currentTime + (delay || 0);
        const osc = c.createOscillator();
        const amp = c.createGain();
        osc.type = type || "sine";
        osc.frequency.setValueAtTime(freq, t0);
        if (slideTo) osc.frequency.exponentialRampToValueAtTime(Math.max(30, slideTo), t0 + dur);
        amp.gain.setValueAtTime(0.0001, t0);
        amp.gain.exponentialRampToValueAtTime(gain || 0.3, t0 + 0.012);
        amp.gain.exponentialRampToValueAtTime(0.0001, t0 + dur);
        osc.connect(amp); amp.connect(master);
        osc.start(t0); osc.stop(t0 + dur + 0.03);
    }

    function noise(dur, gain, freq, delay) {
        const c = ensure(); if (!c || !enabled) return;
        const t0 = c.currentTime + (delay || 0);
        const frames = Math.floor(c.sampleRate * dur);
        const buffer = c.createBuffer(1, frames, c.sampleRate);
        const data = buffer.getChannelData(0);
        for (let i = 0; i < frames; i++) data[i] = (Math.random() * 2 - 1) * (1 - i / frames);
        const src = c.createBufferSource(); src.buffer = buffer;
        const filter = c.createBiquadFilter();
        filter.type = "bandpass"; filter.frequency.value = freq || 900; filter.Q.value = 1.1;
        const amp = c.createGain(); amp.gain.value = gain || 0.25;
        src.connect(filter); filter.connect(amp); amp.connect(master);
        src.start(t0);
    }

    const cues = {
        ui:      () => tone(520, 0.06, "square", 0.12),
        turn:    () => { tone(392, 0.14, "triangle", 0.2); tone(588, 0.18, "triangle", 0.14, null, 0.07); },
        move:    () => { noise(0.26, 0.16, 620); tone(180, 0.22, "sine", 0.14, 320); },
        capture: () => { tone(330, 0.12, "sawtooth", 0.16); tone(494, 0.16, "sawtooth", 0.16, null, 0.09); tone(659, 0.26, "triangle", 0.18, null, 0.18); },
        lost:    () => { tone(300, 0.3, "sawtooth", 0.18, 110); noise(0.3, 0.14, 380); },
        battle:  () => { tone(90, 0.34, "sawtooth", 0.26, 60); noise(0.22, 0.2, 1500); },
        reveal:  () => { noise(0.12, 0.18, 2400); tone(740, 0.1, "square", 0.14); tone(988, 0.16, "square", 0.12, null, 0.08); },
        threat:  () => { tone(146, 0.7, "sawtooth", 0.2, 98); tone(155, 0.7, "sine", 0.14, 104); noise(0.5, 0.1, 260); },
        resource:() => tone(880, 0.09, "triangle", 0.14, 1180),
        error:   () => { tone(150, 0.2, "square", 0.18, 96); },
        victory: () => { [523, 659, 784, 1046, 1318].forEach((f, i) => tone(f, 0.42, "triangle", 0.2, null, i * 0.11)); noise(0.8, 0.08, 3200, 0.1); }
    };

    return {
        init(on) { enabled = !!on; ensure(); document.addEventListener("pointerdown", unlock, { once: true }); },
        setEnabled(on) { enabled = !!on; if (on) { unlock(); } },
        play(name) { if (!enabled) return; unlock(); const cue = cues[name]; if (cue) { try { cue(); } catch (e) { } } }
    };
})();

// Прокрутка журнала событий к последней записи.
window.metroUi = {
    scrollToEnd(el) { if (el) el.scrollTop = el.scrollHeight; }
};