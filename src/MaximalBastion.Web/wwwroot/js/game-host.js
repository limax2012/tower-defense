window.maximalBastion = (() => {
    let instance = null;
    let running = false;
    let clipboardText = "";
    let frameCount = 0;
    let sampleStartedAt = 0;
    let accumulatedTickTime = 0;
    let maximumTickTime = 0;
    let maximumFrameGap = 0;
    let previousFrameAt = 0;
    let previousRenderAt = 0;
    let recentCount = 0;
    let recentIndex = 0;
    const recentTicks = new Float64Array(120);
    const recentFrames = new Float64Array(120);
    let pendingFrameTime = 0;
    let clockInterrupted = false;
    let lastError = "";
    let initialTickComplete = false;
    let runtimeStage = "browser startup";
    let fullscreenPending = false;
    let resizeObserver = null;
    let immediateAudioParameterDepth = 0;
    let immediateAudioParameterWrites = 0;
    const mobileMode = new URLSearchParams(window.location.search).get("surface") === "mobile";
    let mobileStateAt = 0;
    let mobileReadySent = false;
    let mobileSuspended = false;
    const targetFrameTime = 1000 / 60;
    const maximumCanvasWidth = 2560;
    const maximumCanvasHeight = 1440;
    const maximumCanvasPixels = maximumCanvasWidth * maximumCanvasHeight;
    // The storage namespace is stable so existing browser saves remain available.
    const storagePrefix = "minimal-bastion:file:";
    const pointer = {
        x: 0,
        y: 0,
        leftPressed: false,
        leftReleased: false,
        leftDown: false,
        rightPressed: false,
        middlePressed: false
    };

    function deliverMobile(message) {
        const encoded = typeof message === "string" ? message : JSON.stringify(message);
        if (window.MaximalBastionMobile?.postMessage)
            window.MaximalBastionMobile.postMessage(encoded);
        else if (window.parent !== window)
            window.parent.postMessage({ source: "maximal-bastion", data: encoded }, window.location.origin);
    }

    function setMobileSuspended(suspended) {
        mobileSuspended = !!suspended;
        if (mobileMode && initialTickComplete)
            instance?.invokeMethod("SetMobileSuspended", mobileSuspended);
        previousFrameAt = 0;
        pendingFrameTime = 0;
    }

    const setTargetAtTime = window.nkAudioParam?.SetTargetAtTime;
    if (typeof setTargetAtTime === "function") {
        window.nkAudioParam.SetTargetAtTime = function (uid, module, data) {
            if (immediateAudioParameterDepth <= 0)
                return setTargetAtTime(uid, module, data);

            const parameter = window.nkJSObject?.GetObject(uid);
            if (!parameter)
                return setTargetAtTime(uid, module, data);

            const target = module.HEAPF32[(data + 0) >> 2];
            const startTime = module.HEAPF32[(data + 4) >> 2];
            if (!Number.isFinite(target) || startTime !== 0)
                return setTargetAtTime(uid, module, data);

            parameter.cancelScheduledValues(0);
            parameter.value = target;
            immediateAudioParameterWrites++;
        };
    }

    function updatePointerPosition(event) {
        const canvas = document.getElementById("theCanvas");
        if (!canvas) return;
        const bounds = canvas.getBoundingClientRect();
        pointer.x = Math.round((event.clientX - bounds.left) * canvas.width / Math.max(1, bounds.width));
        pointer.y = Math.round((event.clientY - bounds.top) * canvas.height / Math.max(1, bounds.height));
    }

    function resizeCanvas() {
        const canvas = document.getElementById("theCanvas");
        const holder = document.getElementById("canvasHolder");
        if (!canvas || !holder) return;
        const cssWidth = Math.max(1, holder.clientWidth);
        const cssHeight = Math.max(1, holder.clientHeight);
        const desiredPixelRatio = Math.min(2, Math.max(1, window.devicePixelRatio || 1));
        const pixelRatio = Math.min(
            desiredPixelRatio,
            maximumCanvasWidth / cssWidth,
            maximumCanvasHeight / cssHeight,
            Math.sqrt(maximumCanvasPixels / (cssWidth * cssHeight)));
        const width = Math.max(1, Math.round(cssWidth * pixelRatio));
        const height = Math.max(1, Math.round(cssHeight * pixelRatio));
        const changed = canvas.width !== width || canvas.height !== height;
        if (canvas.width !== width) canvas.width = width;
        if (canvas.height !== height) canvas.height = height;
        if (changed) publishBrowserDisplayState();
    }

    function scheduleCanvasResize() {
        resizeCanvas();
        window.requestAnimationFrame(() => {
            resizeCanvas();
            window.requestAnimationFrame(resizeCanvas);
        });
        window.setTimeout(resizeCanvas, 100);
        window.setTimeout(resizeCanvas, 300);
    }

    function isGameFullscreen() {
        const holder = document.getElementById("canvasHolder");
        return !!holder && document.fullscreenElement === holder;
    }

    function publishBrowserDisplayState() {
        const canvas = document.getElementById("theCanvas");
        instance?.invokeMethodAsync(
            "SetBrowserDisplayState",
            isGameFullscreen(),
            fullscreenPending,
            canvas?.width || 0,
            canvas?.height || 0)
            .catch(error => console.warn("Browser display state could not be synchronized.", error));
    }

    async function setFullscreen(enabled) {
        const holder = document.getElementById("canvasHolder");
        if (!holder) return;
        const desired = !!enabled;
        if (desired === isGameFullscreen()) {
            fullscreenPending = false;
            scheduleCanvasResize();
            return;
        }

        fullscreenPending = true;
        publishBrowserDisplayState();
        try {
            if (desired)
                await holder.requestFullscreen();
            else if (document.fullscreenElement)
                await document.exitFullscreen();
        } catch (error) {
            console.warn("Fullscreen display change was not accepted.", error);
        } finally {
            fullscreenPending = false;
            publishBrowserDisplayState();
            scheduleCanvasResize();
        }
    }

    function stopWithError(error, summary) {
        running = false;
        lastError = error?.stack || error?.message || String(error);
        console.error(summary, error);
        publishDiagnostics();
        const errorUi = document.getElementById("blazor-error-ui");
        const errorSummary = document.getElementById("browser-error-summary");
        const detail = error?.message || String(error);
        if (errorSummary)
            errorSummary.textContent = `${summary} (${runtimeStage}) ${detail}`;
        errorUi?.classList.add("visible");
        window.maximalBastionLoading?.fail();
        if (mobileMode) deliverMobile({ type: "fatal", error: `${summary} ${detail}` });
    }

    function frame(timestamp) {
        if (!running || !instance) return;
        if (previousFrameAt > 0) {
            const frameGap = timestamp - previousFrameAt;
            maximumFrameGap = Math.max(maximumFrameGap, frameGap);
            pendingFrameTime = Math.min(targetFrameTime * 2, pendingFrameTime + frameGap);
        } else {
            pendingFrameTime = targetFrameTime;
        }
        previousFrameAt = timestamp;

        if (pendingFrameTime + 0.25 < targetFrameTime) {
            window.requestAnimationFrame(frame);
            return;
        }
        pendingFrameTime = Math.max(0, pendingFrameTime - targetFrameTime);

        const tickStartedAt = performance.now();
        try {
            if (!initialTickComplete) {
                runtimeStage = "game initialization";
                window.maximalBastionLoading?.update("INITIALIZING GRAPHICS AND GAME DATA");
            }
            instance.invokeMethod("Tick", clockInterrupted);
            clockInterrupted = false;
            if (!initialTickComplete) {
                initialTickComplete = true;
                runtimeStage = "main menu";
                window.maximalBastionLoading?.complete();
            }
            if (mobileMode && !mobileReadySent) {
                mobileReadySent = true;
                setMobileSuspended(document.hidden || mobileSuspended);
                deliverMobile({ type: "ready", protocol: 1 });
            }
            if (mobileMode && timestamp - mobileStateAt >= 100) {
                mobileStateAt = timestamp;
                deliverMobile(instance.invokeMethod("MobileState"));
            }
        } catch (error) {
            stopWithError(error, "The browser build stopped during gameplay.");
            return;
        }

        const tickTime = performance.now() - tickStartedAt;
        if (previousRenderAt > 0 && timestamp - previousRenderAt < 1000) {
            recentTicks[recentIndex] = tickTime;
            recentFrames[recentIndex] = timestamp - previousRenderAt;
            recentIndex = (recentIndex + 1) % recentTicks.length;
            recentCount = Math.min(recentCount + 1, recentTicks.length);
        }
        previousRenderAt = timestamp;
        frameCount++;
        accumulatedTickTime += tickTime;
        maximumTickTime = Math.max(maximumTickTime, tickTime);
        if (frameCount % 30 === 0)
            publishDiagnostics();
        window.requestAnimationFrame(frame);
    }

    function getDiagnostics() {
        const now = performance.now();
        const elapsed = Math.max(1, now - sampleStartedAt);
        const ticks = Array.from(recentTicks.subarray(0, recentCount)).sort((a, b) => a - b);
        const frames = Array.from(recentFrames.subarray(0, recentCount)).sort((a, b) => a - b);
        const frameTotal = frames.reduce((sum, value) => sum + value, 0);
        return {
            recentFramesPerSecond: frameTotal > 0 ? recentCount * 1000 / frameTotal : 0,
            recentAverageTickMs: ticks.length ? ticks.reduce((sum, value) => sum + value, 0) / ticks.length : 0,
            recentP95TickMs: ticks[Math.max(0, Math.ceil(ticks.length * .95) - 1)] || 0,
            recentP95FrameMs: frames[Math.max(0, Math.ceil(frames.length * .95) - 1)] || 0,
            frames: frameCount,
            elapsedMs: elapsed,
            framesPerSecond: frameCount * 1000 / elapsed,
            averageTickMs: frameCount > 0 ? accumulatedTickTime / frameCount : 0,
            maximumTickMs: maximumTickTime,
            maximumFrameGapMs: maximumFrameGap,
            canvasWidth: document.getElementById("theCanvas")?.width || 0,
            canvasHeight: document.getElementById("theCanvas")?.height || 0,
            canvasPixelRatio: (document.getElementById("theCanvas")?.width || 0) /
                Math.max(1, document.getElementById("theCanvas")?.clientWidth || 1),
            devicePixelRatio: window.devicePixelRatio || 1,
            runtimeStage,
            immediateAudioParameterWrites,
            lastError
        };
    }

    function publishDiagnostics() {
        const canvas = document.getElementById("theCanvas");
        const diagnostics = getDiagnostics();
        if (canvas)
            canvas.setAttribute("data-performance", JSON.stringify(diagnostics));
    }

    function preventBrowserShortcuts(event) {
        if (["ArrowLeft", "ArrowRight", "ArrowUp", "ArrowDown", " ", "Tab", "F11"].includes(event.key))
            event.preventDefault();
    }

    return {
        storage: {
            readAll() {
                if (window.maximalBastionNativeFiles) return window.maximalBastionNativeFiles;
                const files = {};
                for (let index = 0; index < localStorage.length; index++) {
                    const key = localStorage.key(index);
                    if (!key || !key.startsWith(storagePrefix)) continue;
                    files[key.substring(storagePrefix.length)] = localStorage.getItem(key) || "";
                }
                return files;
            },
            write(path, contents) {
                if (window.maximalBastionNativeFiles) {
                    window.maximalBastionNativeFiles[path] = contents;
                    deliverMobile({ type: "storage", path, contents });
                    return;
                }
                localStorage.setItem(storagePrefix + path, contents);
            },
            remove(path) {
                if (window.maximalBastionNativeFiles) {
                    delete window.maximalBastionNativeFiles[path];
                    deliverMobile({ type: "storage", path, contents: null });
                    return;
                }
                localStorage.removeItem(storagePrefix + path);
            }
        },
        mobile: {
            enabled: () => mobileMode,
            send(request) {
                if (!mobileMode || !initialTickComplete) throw new Error("The mobile engine is not ready.");
                const response = instance.invokeMethod("MobileRequest", request);
                deliverMobile(response);
                return response;
            },
            suspend: setMobileSuspended
        },
        clipboard: {
            read() {
                return clipboardText;
            },
            write(text) {
                clipboardText = text || "";
                navigator.clipboard?.writeText(clipboardText).catch(() => {});
                return true;
            }
        },
        audio: {
            setImmediateParameters(enabled) {
                if (enabled)
                    immediateAudioParameterDepth++;
                else
                    immediateAudioParameterDepth = Math.max(0, immediateAudioParameterDepth - 1);
            }
        },
        pointer: {
            read() {
                const snapshot = {
                    x: pointer.x,
                    y: pointer.y,
                    leftPressed: pointer.leftPressed,
                    leftReleased: pointer.leftReleased,
                    leftDown: pointer.leftDown,
                    rightPressed: pointer.rightPressed,
                    middlePressed: pointer.middlePressed,
                    active: !document.hidden
                };
                pointer.leftPressed = false;
                pointer.leftReleased = false;
                pointer.rightPressed = false;
                pointer.middlePressed = false;
                return snapshot;
            }
        },
        setFullscreen,
        setRuntimeStage(stage) {
            runtimeStage = stage || "gameplay";
        },
        hasInputFocus() {
            return !document.hidden && document.hasFocus();
        },
        diagnostics: {
            read(reset = false) {
                const now = performance.now();
                const result = getDiagnostics();
                if (reset) {
                    frameCount = 0;
                    sampleStartedAt = now;
                    accumulatedTickTime = 0;
                    maximumTickTime = 0;
                    maximumFrameGap = 0;
                    previousFrameAt = 0;
                    previousRenderAt = 0;
                    recentCount = 0;
                    recentIndex = 0;
                    pendingFrameTime = 0;
                    lastError = "";
                }
                publishDiagnostics();
                return result;
            }
        },
        start(dotNetInstance) {
            instance = dotNetInstance;
            publishBrowserDisplayState();
            scheduleCanvasResize();
            window.addEventListener("resize", scheduleCanvasResize);
            window.visualViewport?.addEventListener("resize", scheduleCanvasResize);
            document.addEventListener("fullscreenchange", () => {
                fullscreenPending = false;
                publishBrowserDisplayState();
                scheduleCanvasResize();
            });
            document.addEventListener("fullscreenerror", () => {
                fullscreenPending = false;
                publishBrowserDisplayState();
                scheduleCanvasResize();
            });
            const holder = document.getElementById("canvasHolder");
            if (holder && window.ResizeObserver) {
                resizeObserver?.disconnect();
                resizeObserver = new ResizeObserver(scheduleCanvasResize);
                resizeObserver.observe(holder);
            }
            window.addEventListener("keydown", preventBrowserShortcuts, { passive: false });
            window.addEventListener("paste", event => {
                clipboardText = event.clipboardData?.getData("text") || clipboardText;
            });
            window.addEventListener("wheel", event => event.preventDefault(), { passive: false });
            document.getElementById("theCanvas")?.addEventListener("contextmenu", event => event.preventDefault());
            const canvas = document.getElementById("theCanvas");
            // A hidden tab may receive no animation frames until focus has already returned.
            document.addEventListener("visibilitychange", () => { clockInterrupted = true; });
            window.addEventListener("blur", () => { clockInterrupted = true; });
            if (mobileMode) {
                document.addEventListener("visibilitychange", () => setMobileSuspended(document.hidden));
                window.addEventListener("message", event => {
                    if (event.origin !== window.location.origin || event.source !== window.parent ||
                        event.data?.source !== "maximal-bastion-flutter") return;
                    if (typeof event.data.request === "string") window.maximalBastion.mobile.send(event.data.request);
                    if (typeof event.data.suspended === "boolean") setMobileSuspended(event.data.suspended);
                });
            }
            canvas?.addEventListener("webglcontextlost", event => {
                event.preventDefault();
                stopWithError(new Error("WebGL graphics context lost"), "Browser graphics resources were interrupted.");
            });
            canvas?.addEventListener("pointermove", updatePointerPosition);
            canvas?.addEventListener("pointerdown", event => {
                updatePointerPosition(event);
                if (event.button === 0) {
                    pointer.leftPressed = true;
                    pointer.leftDown = true;
                }
                else if (event.button === 1) pointer.middlePressed = true;
                else if (event.button === 2) pointer.rightPressed = true;
                canvas.setPointerCapture?.(event.pointerId);
            });
            canvas?.addEventListener("pointerup", event => {
                updatePointerPosition(event);
                if (event.button === 0) {
                    pointer.leftReleased = true;
                    pointer.leftDown = false;
                }
                canvas.releasePointerCapture?.(event.pointerId);
            });
            canvas?.addEventListener("pointercancel", () => {
                pointer.leftDown = false;
                pointer.leftReleased = true;
            });
            running = true;
            initialTickComplete = false;
            runtimeStage = "first game frame";
            window.maximalBastionLoading?.update("STARTING GRAPHICS PIPELINE");
            sampleStartedAt = performance.now();
            previousFrameAt = 0;
            pendingFrameTime = 0;
            publishDiagnostics();
            window.requestAnimationFrame(frame);
        }
    };
})();
