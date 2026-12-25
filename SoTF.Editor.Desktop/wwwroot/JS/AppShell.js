document.addEventListener("keydown", (event) => {
    if ((event.key === "Enter" || event.key === " ") && event.target instanceof HTMLElement && event.target.hasAttribute("data-keyclick")) {
        event.preventDefault();
        event.target.click();
    }
});

(() => {
    let opener = null;
    let menu = null;
    const itemsOf = (popover) => [...popover.querySelectorAll('[role="menuitem"]:not([aria-disabled="true"])')];

    const focusPicked = (tries = 30) => {
        requestAnimationFrame(() => {
            const popover = document.querySelector(".mud-popover-open:has(.mud-menu-item)");
            if (!popover) {
                if (tries > 0) focusPicked(tries - 1);
                return;
            }
            menu = popover;
            const items = itemsOf(popover);
            const item = items.find((candidate) => candidate.querySelector(".mud-menu-item-icon")) ?? items[0];
            if (item) {
                const list = item.closest(".mud-menu-list") ?? popover;
                item.focus({ preventScroll: true });
                list.scrollTop = item.offsetTop - (list.clientHeight - item.offsetHeight) / 2;
            }
        });
    };

    document.addEventListener(
        "click",
        (event) => {
            const button = event.target instanceof Element ? event.target.closest("[data-menu-at]") : null;
            if (!button) return;
            opener = button;
            if (event.isTrusted) {
                event.stopImmediatePropagation();
                event.preventDefault();
                const rect = button.getBoundingClientRect();
                button.dispatchEvent(new MouseEvent("click", { bubbles: true, cancelable: true, clientX: rect.left, clientY: rect.bottom }));
            }
            focusPicked();
        },
        true
    );

    window.addEventListener(
        "keydown",
        (event) => {
            const item = event.target instanceof Element ? event.target.closest('[role="menuitem"]') : null;
            if (!item || !menu?.classList.contains("mud-popover-open") || !menu.contains(item)) return;
            if (event.key === "ArrowDown" || event.key === "ArrowUp") {
                event.preventDefault();
                event.stopPropagation();
                const items = itemsOf(menu);
                items[items.indexOf(item) + (event.key === "ArrowDown" ? 1 : -1)]?.focus();
            } else if (event.key === "Enter" || event.key === " " || event.key === "Escape") {
                if (event.key !== "Escape") {
                    event.preventDefault();
                    event.stopPropagation();
                    item.click();
                }
                const button = opener;
                setTimeout(() => button?.isConnected && button.focus());
            }
        },
        true
    );
})();

window.addEventListener(
    "keydown",
    (event) => {
        if (event.key !== "Escape") return;
        const activator = document.querySelector('.mud-menu :is(button, .mud-menu-activator)[aria-expanded="true"]');
        if (!activator) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        activator.click();
        activator.focus?.();
    },
    true
);

document.addEventListener("click", (event) => {
    if (event.target instanceof Element && event.target.closest(".info-icon")) {
        event.preventDefault();
    }
});

window.sotfShell = {
    isInUse: () =>
        document.querySelector(".mud-dialog, .mud-popover-open:not(.mud-tooltip)") !== null ||
        document.activeElement?.matches("input:not([type=checkbox], [type=radio]), textarea") === true,
    setLanguage: (culture, errorText, reloadText) => {
        document.documentElement.lang = culture;
        document.querySelector("#blazor-error-ui span").textContent = errorText;
        document.querySelector("#blazor-error-ui .reload").textContent = reloadText;
    },
};

document.addEventListener("dragover", (event) => event.preventDefault());
document.addEventListener("drop", (event) => {
    event.preventDefault();
    if (event.dataTransfer?.files.length && window.chrome?.webview && !document.querySelector(".mud-dialog")) {
        window.chrome.webview.postMessageWithAdditionalObjects("SavegameDropped", event.dataTransfer.files);
    }
});

window.sotfMap = (() => {
    const mapSize = 4096;
    const maxZoom = 2;
    const dragThreshold = 4;
    const glideTime = 250;
    const clusterPixels = 24;
    let state = null;
    let frame = 0;
    let clusterTimer = 0;

    let sent = null;

    const cluster = () => {
        clearTimeout(clusterTimer);
        if (!state || sent?.layer !== state.layer) return;
        const { points } = sent;
        const groups = [];
        const loose = [];
        const folds = state.zoom < maxZoom * 0.99;
        const radius = clusterPixels / state.zoom;
        const seeds = new Map();
        points.forEach((point, index) => {
            if (point.solo || !folds) {
                loose.push(index);
                return;
            }
            const column = Math.floor(point.x / radius);
            const row = Math.floor(point.y / radius);
            let home = null;
            for (let stepX = -1; stepX <= 1 && !home; stepX++) {
                for (let stepY = -1; stepY <= 1 && !home; stepY++) {
                    home = seeds.get((column + stepX) * 65536 + row + stepY)?.find((group) => Math.hypot(group.x - point.x, group.y - point.y) < radius);
                }
            }
            if (home) {
                home.members.push(index);
                return;
            }
            const group = { x: point.x, y: point.y, members: [index] };
            groups.push(group);
            const cell = column * 65536 + row;
            if (!seeds.has(cell)) seeds.set(cell, []);
            seeds.get(cell).push(group);
        });
        const bubbles = [];
        for (const group of groups) {
            if (group.members.length < 2) {
                loose.push(group.members[0]);
                continue;
            }
            group.x = group.members.reduce((sum, index) => sum + points[index].x, 0) / group.members.length;
            group.y = group.members.reduce((sum, index) => sum + points[index].y, 0) / group.members.length;
            bubbles.push(group);
        }
        state.loose = loose.sort((first, second) => first - second);
        state.groups = bubbles;
        state.bubbles.forEach((bubble) => bubble.remove());
        state.bubbles.clear();
        state.zoomClustered = state.zoom;
        draw();
    };

    const clusterSoon = () => {
        clearTimeout(clusterTimer);
        clusterTimer = setTimeout(cluster, 120);
    };

    const viewOf = () => {
        const { width, height, x, y, zoom } = state;
        return { left: -x / zoom, top: -y / zoom, right: (width - x) / zoom, bottom: (height - y) / zoom };
    };

    const iconOf = (point, index) => {
        const icon = document.createElement("img");
        icon.src = point.icon;
        icon.alt = point.title;
        icon.className = "map-poi";
        icon.setAttribute("role", "button");
        icon.tabIndex = -1;
        icon.dataset.keyclick = "";
        icon.style.cssText = point.style;
        icon.pointIndex = index;
        return icon;
    };

    const bubbleOf = (group) => {
        const { points } = sent;
        const bubble = document.createElement("span");
        bubble.className = "map-cluster";
        bubble.textContent = group.members.length;
        bubble.style.setProperty("--x", group.x);
        bubble.style.setProperty("--y", group.y);
        const size = Math.min(28 + Math.log2(group.members.length) * 2, 36);
        bubble.style.setProperty("--cluster-size", `${(Math.round((size * devicePixelRatio) / 2) * 2) / devicePixelRatio}px`);
        bubble.members = group.members.flatMap((index) => [points[index].x, points[index].y]);
        return bubble;
    };

    const draw = () => {
        if (!state?.loose || sent?.layer !== state.layer) return;
        const view = viewOf();
        const marginX = (view.right - view.left) / 2;
        const marginY = (view.bottom - view.top) / 2;
        const area = { left: view.left - marginX, top: view.top - marginY, right: view.right + marginX, bottom: view.bottom + marginY };
        state.drawn = area;
        const inside = ({ x, y }) => x >= area.left && x <= area.right && y >= area.top && y <= area.bottom;
        const { points } = sent;
        const icons = new Set(state.loose.filter((index) => inside(points[index])));
        state.icons.forEach((icon, index) => {
            if (icons.has(index)) return;
            icon.remove();
            state.icons.delete(index);
        });
        const added = document.createDocumentFragment();
        icons.forEach((index) => {
            if (state.icons.has(index)) return;
            const icon = iconOf(points[index], index);
            state.icons.set(index, icon);
            added.append(icon);
        });
        state.layer.append(added);
        const bubbles = document.createDocumentFragment();
        state.groups.forEach((group) => {
            const shown = state.bubbles.get(group);
            if (!inside(group)) {
                shown?.remove();
                state.bubbles.delete(group);
            } else if (!shown) {
                const bubble = bubbleOf(group);
                state.bubbles.set(group, bubble);
                bubbles.append(bubble);
            }
        });
        state.clusters.append(bubbles);
        const focused = state.icons.get(state.focusNext);
        if (focused) {
            focused.focus({ preventScroll: true });
            state.focusNext = undefined;
        }
    };

    const setPoints = (layer, points) => {
        sent = { layer, points };
        if (state?.layer !== layer) return;
        state.icons.forEach((icon) => icon.remove());
        state.icons.clear();
        cluster();
    };

    const hideLabel = () => state?.label?.classList.add("idle");
    const showLabel = (point) => {
        const { label } = state;
        if (!label) return;
        const bounds = point.getBoundingClientRect();
        const panel = label.offsetParent.getBoundingClientRect();
        label.textContent = point.alt;
        label.style.left = `${bounds.left + bounds.width / 2 - panel.left}px`;
        label.style.top = `${bounds.top - panel.top}px`;
        label.classList.remove("idle");
    };

    const scaleMarks = () => {
        if (state.markZoom === state.zoom && state.ratio === devicePixelRatio) return;
        state.markZoom = state.zoom;
        state.ratio = devicePixelRatio;
        state.canvas.style.setProperty("--map-zoom", state.zoom);
        state.canvas.style.setProperty("--dpr", state.ratio);
    };

    const toMap = (clientX, clientY) => {
        if (!state) return null;
        const bounds = state.viewport.getBoundingClientRect();
        return [(clientX - bounds.left - state.x) / state.zoom, (clientY - bounds.top - state.y) / state.zoom, state.zoom];
    };

    const placePreview = () => {
        const preview = state?.preview;
        if (!preview) return;
        const idle = !state.pointer;
        preview.line.ownerSVGElement.classList.toggle("idle", idle);
        preview.ghost.classList.toggle("idle", idle);
        if (idle) return;
        const [x, y] = toMap(state.pointer.x, state.pointer.y);
        preview.line.setAttribute("x2", x);
        preview.line.setAttribute("y2", y);
        preview.ghost.style.setProperty("--x", x);
        preview.ghost.style.setProperty("--y", y);
    };

    const apply = () => {
        hideLabel();

        const bounds = state.viewport.getBoundingClientRect();
        const snap = (value, origin) => Math.round((value + origin) * devicePixelRatio) / devicePixelRatio - origin;
        state.canvas.style.transform = `translate(${snap(state.x, bounds.left)}px, ${snap(state.y, bounds.top)}px) scale(${state.zoom})`;
        scaleMarks();
        const view = viewOf();
        const area = state.drawn;
        if (area && (view.left < area.left || view.top < area.top || view.right > area.right || view.bottom > area.bottom)) {
            draw();
        }
        if (state.zoomClustered !== undefined && state.zoomClustered !== state.zoom) {
            clusterSoon();
        }
        placePreview();
    };

    const stop = () => {
        cancelAnimationFrame(frame);
        state.target = null;
    };

    const glideTo = (x, y, zoom) => {
        stop();
        const from = { x: state.x, y: state.y, zoom: state.zoom };
        const zooms = Math.abs(zoom / from.zoom - 1) > 0.001;
        const start = performance.now();
        state.target = { x, y, zoom };
        const step = (now) => {
            if (!state?.target) return;
            const progress = Math.min((now - start) / glideTime, 1);
            const eased = 1 - (1 - progress) ** 3;
            state.zoom = from.zoom * (zoom / from.zoom) ** eased;
            const share = zooms ? (from.zoom - state.zoom) / (from.zoom - zoom) : eased;
            state.x = from.x + (x - from.x) * share;
            state.y = from.y + (y - from.y) * share;
            apply();
            if (progress < 1) {
                frame = requestAnimationFrame(step);
            } else {
                state.target = null;
            }
        };
        frame = requestAnimationFrame(step);
    };

    const zoomAt = (pointX, pointY, factor) => {
        const view = state.target ?? state;
        const zoom = Math.min(Math.max(view.zoom * factor, state.minZoom), maxZoom);
        state.fitted = false;
        glideTo(pointX - ((pointX - view.x) * zoom) / view.zoom, pointY - ((pointY - view.y) * zoom) / view.zoom, zoom);
    };

    const wholeMap = () => {
        const { width, height } = state;
        const zoom = Math.min(width, height) / mapSize;
        state.minZoom = zoom / 2;
        state.fitted = true;
        return { x: (width - mapSize * zoom) / 2, y: (height - mapSize * zoom) / 2, zoom };
    };

    const fit = () => {
        stop();
        Object.assign(state, wholeMap());
        apply();
    };

    const init = (viewport, canvas, page) => {
        state?.observer.disconnect();
        state = { viewport, canvas, page, drag: null, moved: false, width: viewport.clientWidth, height: viewport.clientHeight, icons: new Map(), bubbles: new Map() };
        state.clusters = canvas.querySelector(".map-clusters");
        state.layer = canvas.querySelector(".map-points");
        state.label = viewport.parentElement.querySelector(".map-label");
        fit();

        cluster();

        viewport.addEventListener("pointerover", (event) => {
            const point = event.target instanceof Element ? event.target.closest(".map-poi, .map-pin") : null;
            if (point?.alt && !state.drag) {
                showLabel(point);
            } else {
                hideLabel();
            }
        });
        viewport.addEventListener("pointerout", hideLabel);

        canvas.querySelector(".map-image")?.decode().catch(() => {});

        state.observer = new ResizeObserver(() => {
            if (!viewport.isConnected || state?.viewport !== viewport) return;
            const grownX = viewport.clientWidth - state.width;
            const grownY = viewport.clientHeight - state.height;
            state.width = viewport.clientWidth;
            state.height = viewport.clientHeight;
            if (state.fitted) {
                fit();
            } else {
                stop();
                state.x += grownX / 2;
                state.y += grownY / 2;
                apply();
            }
        });
        state.observer.observe(viewport);

        viewport.addEventListener(
            "wheel",
            (event) => {
                event.preventDefault();
                const bounds = viewport.getBoundingClientRect();
                const delta = Math.min(Math.max(event.deltaY, -200), 200);
                zoomAt(event.clientX - bounds.left, event.clientY - bounds.top, 1.2 ** (-delta / 100));
            },
            { passive: false }
        );

        viewport.addEventListener("keydown", (event) => {
            if ((event.key === "Enter" || event.key === " ") && event.target.classList?.contains("map-poi")) {
                event.preventDefault();
                event.stopPropagation();
                const bounds = event.target.getBoundingClientRect();
                event.target.dispatchEvent(new MouseEvent("click", { bubbles: true, clientX: bounds.left + bounds.width / 2, clientY: bounds.top + bounds.height / 2 }));
                return;
            }
            const step = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[event.key];
            if (!step) return;
            event.preventDefault();
            const order = state.loose ?? [];
            if (order.length === 0) return;
            const current = order.indexOf(document.activeElement?.pointIndex);
            const next = order[current < 0 ? (step > 0 ? 0 : order.length - 1) : (current + step + order.length) % order.length];
            state.focusNext = next;
            state.icons.get(next)?.focus({ preventScroll: true });
            panTo(sent.points[next].x, sent.points[next].y);
        });

        viewport.addEventListener("contextmenu", (event) => event.preventDefault());

        viewport.addEventListener("dragstart", (event) => event.preventDefault());

        viewport.addEventListener("pointermove", (event) => {
            state.pointer = { x: event.clientX, y: event.clientY };
            placePreview();
        });
        viewport.addEventListener("pointerleave", () => {
            state.pointer = null;
            placePreview();
        });

        viewport.addEventListener("pointerdown", (event) => {
            if (event.button !== 0) return;
            hideLabel();
            stop();
            state.drag = { startX: event.clientX, startY: event.clientY, x: state.x, y: state.y };
            state.moved = false;
        });

        viewport.addEventListener(
            "click",
            (event) => {
                if (state.moved) {
                    event.stopPropagation();
                    state.moved = false;
                    return;
                }

                const bubble = event.target instanceof Element ? event.target.closest(".map-cluster") : null;
                if (bubble) {
                    event.stopPropagation();
                    state.page.invokeMethodAsync("ShowStackAsync", bubble.members).catch(() => {});
                }
            },
            true
        );
    };

    window.addEventListener("pointermove", (event) => {
        if (state && !state.viewport.isConnected) {
            state.observer.disconnect();
            hideLabel();
            state = null;
        }
        if (!state?.drag) return;
        const deltaX = event.clientX - state.drag.startX;
        const deltaY = event.clientY - state.drag.startY;
        if (!state.moved && Math.hypot(deltaX, deltaY) < dragThreshold) return;
        state.moved = true;
        state.fitted = false;
        state.viewport.classList.add("dragging");
        state.x = state.drag.x + deltaX;
        state.y = state.drag.y + deltaY;
        apply();
    });

    const watchScaling = () => {
        matchMedia(`(resolution: ${devicePixelRatio}dppx)`).addEventListener(
            "change",
            () => {
                if (state?.viewport.isConnected) {
                    apply();
                    cluster();
                }
                watchScaling();
            },
            { once: true }
        );
    };
    watchScaling();

    const endDrag = () => {
        if (!state) return;
        state.drag = null;
        state.viewport.classList.remove("dragging");
    };
    window.addEventListener("pointerup", endDrag);
    window.addEventListener("pointercancel", endDrag);

    document.addEventListener("keydown", (event) => {
        if (event.key !== "Escape" || !state?.page || !state.viewport.isConnected) return;
        if (document.querySelector(".mud-dialog-container, .mud-popover-open .mud-list")) return;
        if (event.target instanceof Element && event.target.closest("input, textarea, [contenteditable]")) return;
        state.page.invokeMethodAsync("CloseDetailsAsync").catch(() => {});
    });

    const centerOn = (mapX, mapY) => {
        if (!state) return;
        stop();
        state.fitted = false;
        state.zoom = maxZoom / 2;
        state.x = state.width / 2 - mapX * state.zoom;
        state.y = state.height / 2 - mapY * state.zoom;
        apply();
    };

    const panTo = (mapX, mapY) => {
        const zoom = state.target?.zoom ?? state.zoom;
        state.fitted = false;
        glideTo(state.width / 2 - mapX * zoom, state.height / 2 - mapY * zoom, zoom);
    };

    const preview = (on) => {
        if (!state) return;
        const line = on ? state.canvas.querySelector(".map-pick-line line") : null;
        const ghost = on ? state.canvas.querySelector(".map-pick-ghost") : null;
        state.preview = line && ghost ? { line, ghost } : null;
        placePreview();
    };

    const zoomBy = (factor) => {
        if (!state) return;
        zoomAt(state.width / 2, state.height / 2, factor);
    };

    const reset = () => {
        if (!state) return;
        const { x, y, zoom } = wholeMap();
        glideTo(x, y, zoom);
    };

    return { init, points: setPoints, centerOn, toMap, zoomBy, reset, preview };
})();
