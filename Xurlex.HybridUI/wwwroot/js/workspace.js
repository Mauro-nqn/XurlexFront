const handles = new WeakMap();

const clamp = (value, min, max) => Math.max(min, Math.min(max, value));

export function attach(surface, dotnet) {
    let gesture;
    let frame = 0;
    let commits = Promise.resolve();
    let revision = 0;
    let disposed = false;
    const clear = () => {
        for (const property of ["left", "top", "width", "height"]) surface.style.removeProperty(property);
    };
    const paint = () => {
        frame = 0;
        if (!gesture) return;
        const { x, y, width, height } = gesture;
        Object.assign(surface.style, { left: x + "px", top: y + "px", width: width + "px", height: height + "px" });
    };
    const start = event => {
        if (event.button !== 0 || gesture || disposed || surface.classList.contains("maximized")) return;
        const resize = event.target.closest("[data-workspace-resize]");
        const drag = event.target.closest("[data-workspace-drag]");
        if ((!resize && !drag) || !surface.contains(resize || drag)) return;

        const rect = surface.getBoundingClientRect();
        const stage = surface.parentElement.getBoundingClientRect();
        const target = resize || drag;
        gesture = {
            id: event.pointerId, target, resize: Boolean(resize), initialX: event.clientX, initialY: event.clientY,
            initialLeft: rect.left - stage.left, initialTop: rect.top - stage.top,
            initialWidth: rect.width, initialHeight: rect.height, stageWidth: stage.width, stageHeight: stage.height,
            x: rect.left - stage.left, y: rect.top - stage.top, width: rect.width, height: rect.height, moved: false
        };
        try { target.setPointerCapture(event.pointerId); revision++; } catch { gesture = null; }
    };
    const move = event => {
        if (!gesture || event.pointerId !== gesture.id) return;
        if ((event.buttons & 1) === 0) { finish(event, true); return; }
        const g = gesture;
        const dx = event.clientX - g.initialX, dy = event.clientY - g.initialY;
        if (!g.moved && Math.abs(dx) + Math.abs(dy) < 3) return;
        g.moved = true;
        if (g.resize) {
            const maxW = g.stageWidth - g.x, maxH = g.stageHeight - g.y;
            g.width = clamp(g.initialWidth + dx, Math.min(230, maxW), maxW);
            g.height = clamp(g.initialHeight + dy, Math.min(170, maxH), maxH);
        } else {
            g.x = clamp(g.initialLeft + dx, 0, g.stageWidth - g.width);
            g.y = clamp(g.initialTop + dy, 0, g.stageHeight - g.height);
        }
        if (!frame) frame = requestAnimationFrame(paint);
    };
    const finish = (event, missingRelease = false) => {
        if (!gesture || (event.pointerId != null && event.pointerId !== gesture.id)) return;
        const g = gesture;
        const completedRevision = revision;
        const commit = (event.type === "pointerup" || missingRelease) && g.moved;
        cancelAnimationFrame(frame);
        if (commit) paint();
        gesture = null;
        frame = 0;
        if (g.target.hasPointerCapture(g.id)) g.target.releasePointerCapture(g.id);
        if (!commit) {
            clear();
            return;
        }
        commits = commits.then(async () => {
            if (disposed) return;
            try {
                await dotnet.invokeMethodAsync("CommitBounds", ...[g.x, g.y, g.width, g.height].map(Math.round));
            } catch {
                // The component or the circuit may have closed during the gesture.
            } finally {
                if (!disposed && revision === completedRevision) clear();
            }
        });
    };
    const events = [["pointerdown", start], ["pointermove", move], ["pointercancel", finish], ["lostpointercapture", finish]];
    for (const [event, callback] of events) surface.addEventListener(event, callback);
    window.addEventListener("pointerup", finish, true);
    window.addEventListener("blur", finish);
    handles.set(surface, () => {
        disposed = true;
        window.removeEventListener("pointerup", finish, true);
        window.removeEventListener("blur", finish);
        if (gesture && gesture.target.hasPointerCapture(gesture.id)) gesture.target.releasePointerCapture(gesture.id);
        gesture = null;
        cancelAnimationFrame(frame);
        clear();
        for (const [event, callback] of events) surface.removeEventListener(event, callback);
    });
}

export function detach(surface) {
    handles.get(surface)?.();
    handles.delete(surface);
}
