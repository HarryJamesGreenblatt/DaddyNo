function wireFilters() {
    const filters = document.querySelector('.filters');
    if (!filters) return;

    const cards = [...document.querySelectorAll('li[data-kind]')];
    const status = document.querySelector('#filter-status');
    const empty = document.querySelector('#filter-empty');
    filters.hidden = false;
    filters.addEventListener('click', event => {
        const filter = event.target.closest('[data-filter]');
        if (!filter) return;

        for (const button of filters.querySelectorAll('button')) {
            button.setAttribute('aria-pressed', String(button === filter));
        }
        let count = 0;
        for (const card of cards) {
            card.hidden = filter.dataset.filter !== 'all' && card.dataset.kind !== filter.dataset.filter;
            if (!card.hidden) count++;
        }
        status.textContent = `${count} ${count === 1 ? 'project' : 'projects'} shown`;
        empty.hidden = count !== 0;
    });
}

function wireViewer() {
    const viewer = document.querySelector('#viewer');
    if (typeof viewer?.showModal !== 'function') return;

    const content = viewer.querySelector('[data-viewer-content]');
    let opener;
    let pending;

    document.querySelector('#main').addEventListener('click', async event => {
        const link = event.target.closest('a[data-watch]');
        if (!link || event.defaultPrevented || event.button !== 0 ||
            event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;

        const url = new URL(link.href);
        if (url.origin !== location.origin) return;
        event.preventDefault();
        pending?.abort();
        const request = new AbortController();
        pending = request;
        url.searchParams.set('handler', 'Preview');

        try {
            const response = await fetch(url, { signal: request.signal });
            if (!response.ok) throw new Error('Preview is unavailable.');
            const page = new DOMParser().parseFromString(await response.text(), 'text/html');
            const fragment = page.querySelector('[data-preview-content]');
            if (request.signal.aborted) return;
            if (!fragment) throw new Error('Preview content is missing.');

            content.replaceChildren(fragment);
            opener = link;
            viewer.showModal();
            viewer.scrollTop = 0;
        } catch {
            if (!request.signal.aborted) location.assign(link.href);
        }
    });

    viewer.addEventListener('close', () => {
        const video = content.querySelector('video');
        if (video) {
            video.pause();
            video.removeAttribute('src');
            video.load();
        }
        content.replaceChildren();
        opener?.focus();
    });
}

function wireArtworkFallback() {
    document.addEventListener('error', event => {
        if (event.target.matches?.('.poster-image, .preview-teaser')) event.target.hidden = true;
    }, true);

    for (const image of document.querySelectorAll('.poster-image')) {
        if (image.complete && image.naturalWidth === 0) image.hidden = true;
    }
}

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

wireFilters();
wireViewer();
wireArtworkFallback();
wireNeon();
