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

            const teaser = content.querySelector('.preview-teaser');
            if (teaser && !window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
                teaser.muted = true;
                void teaser.play().catch(() => {
                    // Browser autoplay policy can reject playback; the controls remain available.
                });
            }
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

function wireVideoFraming() {
    const sync = video => {
        if (!(video instanceof HTMLVideoElement) || !video.videoWidth || !video.videoHeight) return;

        const screen = video.closest('.screen');
        if (!screen) return;
        screen.classList.toggle('vertical', video.videoHeight > video.videoWidth);
        screen.style.setProperty('--screen-ratio', `${video.videoWidth} / ${video.videoHeight}`);
    };

    document.addEventListener('loadedmetadata', event => sync(event.target), true);
    document.addEventListener('resize', event => sync(event.target), true);
    document.querySelectorAll('.screen video').forEach(sync);
}

wireFilters();
wireViewer();
wireArtworkFallback();
wireVideoFraming();
