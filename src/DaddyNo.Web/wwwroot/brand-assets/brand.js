function wireNeon() {
    const suffix = document.querySelector('.wordmark > span');
    if (typeof suffix?.animate !== 'function' || typeof window.matchMedia !== 'function') return;

    const reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
    const lit = { color: 'var(--neon-lit)', textShadow: 'var(--neon-glow)', easing: 'step-end' };
    const dim = { color: 'var(--neon-dim)', textShadow: 'none', easing: 'step-end' };
    const restrike = { color: 'var(--neon-restrike)', textShadow: 'var(--neon-bloom)', easing: 'ease-out' };
    let flickerTimer;
    let flicker;

    function playFlicker() {
        if (reducedMotion.matches) return;
        flickerTimer = window.setTimeout(playFlicker, 4000);
        if (document.hidden) return;

        const count = 2 + Math.floor(Math.random() * 3);
        // Spread the four-dip burst so it never flashes four times in a second.
        const gap = count === 4 ? 260 : 104;
        const frames = [];
        let time = 0;
        for (let i = 0; i < count; i++) {
            frames.push({ time, ...dim });
            time += i % 2 === 0 ? 120 : 150;
            frames.push({ time, ...restrike });
            frames.push({ time: time + 49, ...lit });
            time += i < count - 1 ? gap : 49;
        }
        flicker = suffix.animate(
            frames.map(({ time: at, ...frame }) => ({ ...frame, offset: at / time })),
            time
        );
    }

    function resetFlicker() {
        window.clearTimeout(flickerTimer);
        flicker?.cancel();
        if (!reducedMotion.matches) flickerTimer = window.setTimeout(playFlicker, 1470);
    }

    reducedMotion.addEventListener('change', resetFlicker);
    resetFlicker();
}

wireNeon();
