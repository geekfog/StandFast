// Scrolling for the sprint schedule view. It opens with today at the left edge, asks for earlier days as the view nears that edge, and keeps the same
// dates in view when they arrive. The scroller's data attributes carry the layout: day width, the axis's first day, today's offset, the load threshold,
// and whether earlier sprints remain to show.
const states = new WeakMap();

const numberAt = (element, name) => Number(element.dataset[name]);

export function attach(scroller, dotNetRef, loadEarlierMethod) {
    const content = scroller.firstElementChild;
    const state = { axisStart: numberAt(scroller, 'axisStart'), pending: false };

    const requestEarlier = () => {
        if (state.pending || scroller.dataset.hasEarlier !== 'true' || scroller.scrollLeft > numberAt(scroller, 'loadThreshold')) {
            return;
        }
        state.pending = true;
        dotNetRef.invokeMethodAsync(loadEarlierMethod)
            .then(added => { state.pending = state.pending && added; })
            .catch(() => { state.pending = false; });
    };

    // Earlier days widen the content at its left edge. Moving the scroll position by the added width, before the browser paints, keeps the same dates in view.
    state.resizeObserver = new ResizeObserver(() => {
        const axisStart = numberAt(scroller, 'axisStart');
        if (axisStart === state.axisStart) {
            return;
        }
        scroller.scrollLeft += (state.axisStart - axisStart) * numberAt(scroller, 'dayWidth');
        state.axisStart = axisStart;
        state.pending = false;
        requestEarlier();
    });
    state.onScroll = requestEarlier;

    scroller.scrollLeft = numberAt(scroller, 'todayOffset');
    state.resizeObserver.observe(content);
    scroller.addEventListener('scroll', state.onScroll, { passive: true });
    states.set(scroller, state);
}

export function scrollToToday(scroller) {
    scroller.scrollTo({ left: numberAt(scroller, 'todayOffset'), behavior: 'smooth' });
}

export function detach(scroller) {
    const state = states.get(scroller);
    if (!state) {
        return;
    }
    state.resizeObserver.disconnect();
    scroller.removeEventListener('scroll', state.onScroll);
    states.delete(scroller);
}
