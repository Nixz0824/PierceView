/**
 * PierceView landing v8 (2.4 GPU Edition)
 * - No auto-jump on load
 * - Multilayer (-1 / -2 / -3) occlusion & click-to-promote interactive demo
 * - Touch / mobile peek toggle + accessible keyboard handling
 * - Reliable stats sync with timeout & local fallback
 */
(() => {
  "use strict";

  try {
    if ("scrollRestoration" in history) history.scrollRestoration = "manual";
  } catch {
    /* ignore */
  }

  const COUNTER_NS = "pierceview-landing-v1";
  const COUNTER_BASE = "https://api.counterapi.dev/v1";
  const COUNTER_TIMEOUT_MS = 4000;
  const KEYS = { views: "views", shares: "shares", github: "github" };
  const LS = {
    viewed: "pv_v6_viewed",
    cache: "pv_v6_stats",
    notes: "pv_v6_notes",
  };

  const DEMO_LOCK_MAX = 48;

  const $ = (s, r = document) => r.querySelector(s);
  const $$ = (s, r = document) => Array.from(r.querySelectorAll(s));

  function toast(msg) {
    const el = $("#toast");
    if (!el) return;
    el.textContent = msg;
    el.hidden = false;
    requestAnimationFrame(() => el.classList.add("show"));
    clearTimeout(toast._t);
    toast._t = setTimeout(() => {
      el.classList.remove("show");
      setTimeout(() => {
        el.hidden = true;
      }, 220);
    }, 1800);
  }

  function formatCount(n) {
    if (n == null || Number.isNaN(n)) return "—";
    if (n >= 1e6) return (n / 1e6).toFixed(1).replace(/\.0$/, "") + "M";
    if (n >= 1e4) return Math.round(n / 1e3) + "k";
    if (n >= 1e3) return (n / 1e3).toFixed(1).replace(/\.0$/, "") + "k";
    return String(n);
  }

  function readCache() {
    try {
      return JSON.parse(localStorage.getItem(LS.cache) || "{}");
    } catch {
      return {};
    }
  }

  function writeCache(p) {
    const n = { ...readCache(), ...p, t: Date.now() };
    localStorage.setItem(LS.cache, JSON.stringify(n));
    return n;
  }

  function paintStats(stats) {
    for (const [k, v] of Object.entries(stats)) {
      const el = document.querySelector(`[data-stat="${k}"]`);
      if (el && v != null) el.textContent = formatCount(v);
    }
  }

  function setStatus(t) {
    const el = $("#statsStatus");
    if (el) el.textContent = t;
  }

  async function fetchWithTimeout(url) {
    const controller = new AbortController();
    const timer = setTimeout(() => controller.abort(), COUNTER_TIMEOUT_MS);
    try {
      const res = await fetch(url, { mode: "cors", signal: controller.signal });
      if (!res.ok) throw new Error("http");
      return await res.json();
    } finally {
      clearTimeout(timer);
    }
  }

  async function counterGet(key) {
    const d = await fetchWithTimeout(`${COUNTER_BASE}/${COUNTER_NS}/${key}/`);
    return Number(d.count ?? d.value ?? 0);
  }

  async function counterUp(key) {
    const d = await fetchWithTimeout(`${COUNTER_BASE}/${COUNTER_NS}/${key}/up`);
    return Number(d.count ?? d.value ?? 0);
  }

  async function bump(key) {
    const local = (Number(readCache()[key]) || 0) + 1;
    writeCache({ [key]: local });
    paintStats({ [key]: local });
    try {
      const remote = await counterUp(key);
      writeCache({ [key]: remote });
      paintStats({ [key]: remote });
      setStatus("计数已同步");
      return remote;
    } catch {
      setStatus("本机累计");
      return local;
    }
  }

  async function trackView() {
    const c = readCache();
    paintStats({
      views: c.views ?? 0,
      shares: c.shares ?? 0,
      github: c.github ?? 0,
    });
    const alreadyViewed = sessionStorage.getItem(LS.viewed) === "1";
    if (!alreadyViewed) {
      sessionStorage.setItem(LS.viewed, "1");
    }
    try {
      const [views, shares, github] = await Promise.all([
        alreadyViewed ? counterGet(KEYS.views) : counterUp(KEYS.views),
        counterGet(KEYS.shares),
        counterGet(KEYS.github),
      ]);
      writeCache({ views, shares, github });
      paintStats({ views, shares, github });
      setStatus("计数已同步");
    } catch {
      if (!alreadyViewed) {
        const localViews = (Number(c.views) || 0) + 1;
        writeCache({ views: localViews });
        paintStats({ views: localViews });
      }
      setStatus("本机累计");
    }
  }

  function initShareGithub() {
    $("#btnShare")?.addEventListener("click", async () => {
      try {
        if (navigator.share) {
          await navigator.share({
            title: "寸镜 / PierceView 2.4 GPU 版本",
            text: "按住 F8 看穿最多四层后台窗口 · Hold F8 to peek and interact",
            url: location.href,
          });
          await bump(KEYS.shares);
          toast("已分享");
          return;
        }
      } catch (e) {
        if (e?.name === "AbortError") return;
      }
      try {
        await navigator.clipboard.writeText(location.href);
        await bump(KEYS.shares);
        toast("链接已复制");
      } catch {
        toast("请手动复制链接");
      }
    });
    $$('a[href*="github.com/Nixz0824/PierceView"]').forEach((a) => {
      a.addEventListener("click", () => bump(KEYS.github));
    });
  }

  function esc(s) {
    return String(s)
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;");
  }

  function escAttr(s) {
    return String(s).replace(/"/g, "&quot;");
  }

  function loadNotes() {
    try {
      return JSON.parse(localStorage.getItem(LS.notes) || "[]");
    } catch {
      return [];
    }
  }

  function renderNotes() {
    const ul = $("#noteList");
    if (!ul) return;
    ul.innerHTML = loadNotes()
      .slice(0, 10)
      .map(
        (n) =>
          `<li><strong>${esc(n.name || "访客")}</strong>${esc(n.body)}</li>`
      )
      .join("");
  }

  function initNotes() {
    renderNotes();
    $("#noteForm")?.addEventListener("submit", (e) => {
      e.preventDefault();
      const name = ($("#noteName")?.value || "").trim().slice(0, 20);
      const body = ($("#noteBody")?.value || "").trim().slice(0, 120);
      if (!body) return;
      const list = loadNotes();
      list.unshift({ name, body, t: Date.now() });
      localStorage.setItem(LS.notes, JSON.stringify(list.slice(0, 24)));
      e.target.reset();
      renderNotes();
      toast("已记录（仅保存在当前浏览器）");
    });
  }

  // ── Phase machine: demo | points | free (footer) ──
  function initPhases() {
    const reel = $("#reel");
    const stage = $("#stage");
    const points = $("#pointsLayer");
    const sideTexts = [$("#sideTextCn"), $("#sideTextEn")].filter(Boolean);
    if (!reel || !stage) return;

    /** @type {'demo' | 'points' | 'free'} */
    let phase = "demo";
    let animating = false;
    let wheelAcc = 0;

    function pinScrollTop() {
      return Math.round(window.innerHeight * 0.55);
    }

    function setPhase(next) {
      if (phase === next) return;
      phase = next;
      const isPoints = next === "points" || next === "free";
      stage.classList.toggle("is-points", isPoints);
      if (points) points.setAttribute("aria-hidden", isPoints ? "false" : "true");
      sideTexts.forEach((el) => {
        el.inert = isPoints;
      });
    }

    function flyToPoints() {
      if (phase !== "demo" || animating) return;
      animating = true;
      setPhase("points");
      window.scrollTo({ top: pinScrollTop(), behavior: "auto" });
      setTimeout(() => {
        animating = false;
        phase = "points";
      }, 780);
    }

    function backToDemo() {
      if (phase === "demo" || animating) return;
      animating = true;
      setPhase("demo");
      window.scrollTo({ top: 0, behavior: "auto" });
      wheelAcc = 0;
      setTimeout(() => {
        animating = false;
        phase = "demo";
      }, 500);
    }

    window.addEventListener(
      "wheel",
      (e) => {
        if (animating) {
          e.preventDefault();
          return;
        }
        if (stage.classList.contains("is-open")) {
          return;
        }
        const y = window.scrollY || 0;

        if (phase === "demo") {
          if (e.deltaY > 0) {
            wheelAcc += e.deltaY;
            e.preventDefault();
            if (wheelAcc > 90) {
              wheelAcc = 0;
              flyToPoints();
            }
          } else {
            wheelAcc = Math.max(0, wheelAcc + e.deltaY);
            if (y > 0) window.scrollTo(0, 0);
            e.preventDefault();
          }
          return;
        }

        if (phase === "points") {
          if (e.deltaY < 0 && y <= pinScrollTop() + 8) {
            e.preventDefault();
            backToDemo();
            return;
          }
          if (e.deltaY > 0) {
            phase = "free";
          }
          return;
        }

        if (phase === "free" && e.deltaY < 0 && y < pinScrollTop() + 40) {
          phase = "points";
          setPhase("points");
        }
      },
      { passive: false }
    );

    let touchY = 0;
    window.addEventListener(
      "touchstart",
      (e) => {
        touchY = e.touches[0]?.clientY || 0;
      },
      { passive: true }
    );
    window.addEventListener(
      "touchend",
      (e) => {
        if (stage.classList.contains("is-open")) return;
        const y2 = e.changedTouches[0]?.clientY || 0;
        const dy = touchY - y2;
        if (phase === "demo" && dy > 48) {
          flyToPoints();
        } else if (
          (phase === "points" || phase === "free") &&
          dy < -48 &&
          window.scrollY <= pinScrollTop() + 48
        ) {
          backToDemo();
        }
      },
      { passive: true }
    );

    window.addEventListener("keydown", (e) => {
      if (e.code === "PageDown" || e.code === "ArrowDown") {
        if (phase === "demo") {
          e.preventDefault();
          flyToPoints();
        }
      }
      if (e.code === "PageUp" || e.code === "ArrowUp") {
        if (phase === "points" && window.scrollY <= pinScrollTop() + 8) {
          e.preventDefault();
          backToDemo();
        }
      }
      if (e.code === "Home") {
        e.preventDefault();
        backToDemo();
      }
    });

    const hardTop = () => {
      window.scrollTo(0, 0);
      setPhase("demo");
      phase = "demo";
      wheelAcc = 0;
    };
    hardTop();
    requestAnimationFrame(hardTop);
    setTimeout(hardTop, 0);
    setTimeout(hardTop, 50);
    window.addEventListener("load", hardTop);

    window.addEventListener(
      "scroll",
      () => {
        if (phase === "demo" && window.scrollY > DEMO_LOCK_MAX) {
          if (!animating) flyToPoints();
        }
      },
      { passive: true }
    );
  }

  // ── Multilayer Portal Demo ──
  function initPortal() {
    const stage = $("#stage");
    const backStack = $("#backStack");
    const portal = $("#portal");
    const portalScroll = $("#portalScroll");
    const ghost = $("#ghost");
    const dropzone = $("#dropzone");
    const dzIdle = $("#dzIdle");
    const dzBody = $("#dzBody");
    const touchPeekBtn = $("#btnTouchPeek");
    if (!stage || !backStack || !portal || !portalScroll) return;

    // Clone full multilayer desktop stack into portal view
    portalScroll.replaceChildren();
    const mirror = backStack.cloneNode(true);
    mirror.removeAttribute("id");
    mirror.querySelectorAll("[id]").forEach((n) => n.removeAttribute("id"));
    portalScroll.appendChild(mirror);

    // Track logical Z-order front-to-back across both original and mirror
    let layerOrder = ["doc", "build", "notes"];

    function applyLayerOrder() {
      [backStack, mirror].forEach((container) => {
        layerOrder.forEach((id, idx) => {
          const win = container.querySelector(`[data-layer-id="${id}"]`);
          if (!win) return;
          const rank = idx + 1;
          win.setAttribute("data-rank", String(rank));
          const badge = win.querySelector(".bg-rank-badge");
          if (badge) badge.textContent = `-${rank}`;
        });
      });
    }

    function promoteLayer(layerId) {
      const idx = layerOrder.indexOf(layerId);
      if (idx <= 0) return;
      layerOrder = [layerId, ...layerOrder.filter((x) => x !== layerId)];
      applyLayerOrder();
      toast("已将深层窗口提升为新 -1 · Promoted to -1");
    }

    function wireInteractions(root) {
      root.querySelectorAll("[data-click]").forEach((btn) => {
        btn.addEventListener("click", (e) => {
          e.preventDefault();
          e.stopPropagation();
          const kind = btn.getAttribute("data-click");
          const fb =
            root.querySelector(".click-feedback") || $("#clickFeedback");
          if (fb) {
            fb.hidden = false;
            fb.textContent =
              kind === "saved"
                ? "已收藏（演示） · Saved (demo)"
                : "标题已复制到剪贴板 · Title copied";
          }
          if (kind === "copied") {
            const title =
              root.querySelector("h2")?.textContent?.trim() || "春日行程草案";
            navigator.clipboard?.writeText(title).catch(() => {});
          }
          toast(kind === "saved" ? "已点击：收藏" : "已点击：复制标题");
        });
      });

      root.querySelectorAll(".bg-window").forEach((win) => {
        win.addEventListener("pointerdown", (e) => {
          if (e.button !== 0) return;
          const id = win.getAttribute("data-layer-id");
          if (id && layerOrder[0] !== id) {
            promoteLayer(id);
          }
        });
      });
    }

    applyLayerOrder();
    wireInteractions(backStack);
    wireInteractions(mirror);

    let open = false;
    let holdKey = false;
    let touchLatched = false;
    let stageW = 1;
    let stageH = 1;
    let stageLeft = 0;
    let stageTop = 0;
    let x = 0;
    let y = 0;
    let ptrX = 0;
    let ptrY = 0;
    let portalW = 300;
    let portalH = 210;
    let rafId = 0;
    let dirty = false;

    /** @type {null | { type: string, src?: string, name?: string }} */
    let payload = null;
    let dragging = false;
    let overDrop = false;

    const portalDocScroll = mirror.querySelector(".webdoc-scroll");

    function measure() {
      const r = stage.getBoundingClientRect();
      stageW = r.width || 1;
      stageH = r.height || 1;
      stageLeft = r.left;
      stageTop = r.top;
      const styles = getComputedStyle(document.documentElement);
      portalW = parseFloat(styles.getPropertyValue("--portal-w")) || 300;
      portalH = parseFloat(styles.getPropertyValue("--portal-h")) || 210;
      portalScroll.style.width = stageW + "px";
      portalScroll.style.height = stageH + "px";
    }

    function clamp(lx, ly) {
      const padX = portalW * 0.32;
      const padY = portalH * 0.32;
      x = Math.min(stageW - padX, Math.max(padX, lx));
      y = Math.min(stageH - padY, Math.max(padY, ly));
    }

    function paint() {
      const halfW = portalW * 0.5;
      const halfH = portalH * 0.5;
      portal.style.transform =
        "translate3d(" + (x - halfW) + "px," + (y - halfH) + "px,0)";
      portalScroll.style.transform =
        "translate3d(" + (-x + halfW) + "px," + (-y + halfH) + "px,0)";
      stage.style.setProperty("--mx", (x / stageW) * 100 + "%");
      stage.style.setProperty("--my", (y / stageH) * 100 + "%");
    }

    function hitDrop(cx, cy) {
      if (!dropzone) return;
      const r = dropzone.getBoundingClientRect();
      overDrop =
        cx >= r.left && cx <= r.right && cy >= r.top && cy <= r.bottom;
      dropzone.classList.toggle("is-hot", dragging && overDrop);
    }

    function requestPaint() {
      dirty = true;
      if (rafId) return;
      rafId = requestAnimationFrame(() => {
        rafId = 0;
        if (!dirty) return;
        dirty = false;
        if (dragging && ghost) {
          ghost.style.left = ptrX + "px";
          ghost.style.top = ptrY + "px";
          hitDrop(ptrX, ptrY);
        }
        if (open && (holdKey || touchLatched) && !isScrollingPortal) {
          clamp(ptrX - stageLeft, ptrY - stageTop);
          paint();
        } else if (open && (holdKey || touchLatched)) {
          paint();
        }
      });
    }

    let isScrollingPortal = false;
    let scrollTimer = 0;

    portal.addEventListener(
      "wheel",
      (e) => {
        if (!open || (!holdKey && !touchLatched)) return;
        const sc = portalDocScroll;
        if (!sc) return;
        e.preventDefault();
        e.stopPropagation();
        isScrollingPortal = true;
        sc.scrollTop += e.deltaY;
        clearTimeout(scrollTimer);
        scrollTimer = setTimeout(() => {
          isScrollingPortal = false;
        }, 120);
      },
      { passive: false }
    );

    function openPortal() {
      if (open) return;
      measure();
      open = true;
      stage.classList.add("is-open");
      portal.hidden = false;
      if (ptrX || ptrY) clamp(ptrX - stageLeft, ptrY - stageTop);
      else clamp(stageW * 0.5, stageH * 0.48);
      paint();
      if (touchPeekBtn) {
        touchPeekBtn.textContent = "关闭透视 · Close Peek";
      }
    }

    function endDrag() {
      dragging = false;
      payload = null;
      overDrop = false;
      if (ghost) {
        ghost.hidden = true;
        ghost.innerHTML = "";
      }
      document.body.style.userSelect = "";
      dropzone?.classList.remove("is-hot");
    }

    function commitDrop(p) {
      if (!dzBody || !dzIdle) return;
      dzIdle.hidden = true;
      dzBody.hidden = false;
      dzBody.innerHTML =
        '<img class="thumb" src="' +
        escAttr(p.src || "") +
        '" alt="" /><div>' +
        esc(p.name || "image") +
        "</div>";
      endDrag();
    }

    function closePortal() {
      if (dragging && payload) {
        if (overDrop) {
          commitDrop(payload);
          toast("图片已投放");
        } else {
          toast("已取消");
          endDrag();
        }
      } else {
        endDrag();
      }
      open = false;
      holdKey = false;
      touchLatched = false;
      stage.classList.remove("is-open");
      portal.hidden = true;
      if (touchPeekBtn) {
        touchPeekBtn.textContent = "体验多层透视 · Try Peek";
      }
    }

    function stageInView() {
      const r = stage.getBoundingClientRect();
      return r.bottom > 100 && r.top < window.innerHeight - 50;
    }

    touchPeekBtn?.addEventListener("click", () => {
      if (open) {
        closePortal();
      } else {
        touchLatched = true;
        ptrX = stageLeft + stageW * 0.5;
        ptrY = stageTop + stageH * 0.46;
        openPortal();
        toast("拖动查看后台多层，点击 -2/-3 可提升为 -1");
      }
    });

    window.addEventListener(
      "pointermove",
      (e) => {
        ptrX = e.clientX;
        ptrY = e.clientY;
        if (open || dragging) requestPaint();
      },
      { passive: true }
    );

    window.addEventListener("keydown", (e) => {
      if (e.code === "Escape" && open) {
        e.preventDefault();
        closePortal();
        return;
      }
      if (e.code !== "F8" && e.code !== "Space") return;
      const tag = e.target?.tagName || "";
      if (
        tag === "INPUT" ||
        tag === "TEXTAREA" ||
        tag === "SELECT" ||
        e.target?.isContentEditable ||
        (e.code === "Space" && (tag === "BUTTON" || tag === "A"))
      ) {
        return;
      }
      if (!stageInView()) return;
      if (stage.classList.contains("is-points")) return;
      e.preventDefault();
      if (holdKey) return;
      holdKey = true;
      measure();
      openPortal();
      requestPaint();
    });

    window.addEventListener("keyup", (e) => {
      if (e.code !== "F8" && e.code !== "Space") return;
      if (!holdKey && !open) return;
      e.preventDefault();
      closePortal();
    });

    window.addEventListener("blur", () => {
      if (open || holdKey) closePortal();
    });

    portalScroll.addEventListener(
      "pointerdown",
      (e) => {
        if (!open || (!holdKey && !touchLatched) || e.button !== 0) return;

        const fig = e.target.closest("[data-drag-image], .web-fig");
        if (!fig) return;

        e.preventDefault();
        const img = fig.querySelector("img");
        beginDrag(
          {
            type: "image",
            src: img?.getAttribute("src") || "",
            name:
              fig.querySelector("figcaption")?.textContent?.trim() || "image",
          },
          e
        );
      },
      { passive: false }
    );

    function beginDrag(p, e) {
      if ((!holdKey && !touchLatched) || !open) return;
      payload = p;
      dragging = true;
      document.body.style.userSelect = "none";
      try {
        window.getSelection()?.removeAllRanges();
      } catch {
        /* ignore */
      }
      if (ghost) {
        ghost.hidden = false;
        ghost.innerHTML =
          '<img src="' +
          escAttr(p.src || "") +
          '" alt="" /><div>' +
          esc(p.name || "") +
          "</div>";
        ghost.style.left = e.clientX + "px";
        ghost.style.top = e.clientY + "px";
      }
      hitDrop(e.clientX, e.clientY);
      requestPaint();
    }

    window.addEventListener(
      "resize",
      () => {
        if (!open) return;
        measure();
        clamp(x, y);
        paint();
      },
      { passive: true }
    );
  }

  function boot() {
    window.scrollTo(0, 0);
    initShareGithub();
    initNotes();
    initPhases();
    initPortal();
    trackView();
    window.scrollTo(0, 0);
  }

  if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", boot);
  } else {
    boot();
  }
})();
