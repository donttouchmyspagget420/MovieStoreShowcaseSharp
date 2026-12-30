const state = {
  locales: [],
  locale: null,
  seed: "",
  likes: 5,
  reviews: 3,
  view: "table",
  version: 0,
  tablePage: 1,
  tableItems: [],
  tableVersion: 0,
  tableRequestId: 0,
  expanded: new Set(),
  galleryItems: [],
  galleryNextPage: 1,
  galleryVersion: 0,
  galleryLoading: false,
  galleryRequestId: 0,
};

const activeStages = new Set();

const $ = (selector) => document.querySelector(selector);

function ui(key) {
  return state.locale?.ui?.[key] ?? key;
}

function fmt(template, ...args) {
  return template.replace(/\{(\d+)\}/g, (_, i) => args[Number(i)] ?? "");
}

function el(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text !== undefined) node.textContent = text;
  return node;
}

function hasUi(key) {
  return state.locale?.ui?.[key] !== undefined;
}

async function readErrorResponse(response) {
  let payload = null;
  try {
    payload = await response.json();
  } catch {}
  const raw = payload?.error && typeof payload.error === "object" ? payload.error : payload;
  return {
    code: typeof raw?.code === "string" && raw.code ? raw.code : "UNKNOWN_ERROR",
    message: typeof raw?.message === "string" && raw.message ? raw.message : null,
    action: typeof raw?.action === "string" && raw.action ? raw.action : null,
    upstreamStatus: Number.isInteger(raw?.upstreamStatus) ? raw.upstreamStatus : null,
    providerCode: raw?.providerCode != null && raw.providerCode !== "" ? String(raw.providerCode) : null,
    providerMessage: typeof raw?.providerMessage === "string" && raw.providerMessage ? raw.providerMessage : null,
  };
}

function localizedError(error) {
  const code = typeof error?.code === "string" && error.code ? error.code : "UNKNOWN_ERROR";
  const messageKey = `error_${code}_message`;
  const actionKey = `error_${code}_action`;
  return {
    code,
    message: hasUi(messageKey) ? ui(messageKey) : error?.message || ui("error"),
    action: hasUi(actionKey) ? ui(actionKey) : error?.action || ui("error"),
    upstreamStatus: Number.isInteger(error?.upstreamStatus) ? error.upstreamStatus : null,
    providerCode: error?.providerCode != null && error.providerCode !== "" ? String(error.providerCode) : null,
    providerMessage: typeof error?.providerMessage === "string" && error.providerMessage ? error.providerMessage : null,
  };
}

function createErrorPanel(error, onRetry) {
  const data = localizedError(error);
  const panel = el("div", "error-panel");
  panel.setAttribute("role", "alert");
  panel.append(el("div", "error-title", ui("error")));

  const fields = el("dl", "error-fields");
  fields.append(el("dt", "", ui("errorCode")));
  const codeCell = el("dd");
  codeCell.append(el("code", "error-code", data.code));
  fields.append(codeCell);
  fields.append(el("dt", "", ui("errorMessage")), el("dd", "", data.message));
  fields.append(el("dt", "", ui("errorAction")), el("dd", "", data.action));

  const detailParts = [];
  if (data.providerCode) detailParts.push(fmt(ui("errorProviderCodeLine"), data.providerCode));
  if (data.upstreamStatus !== null) detailParts.push(`HTTP ${data.upstreamStatus}`);
  const detailText = [detailParts.join(" · "), data.providerMessage].filter(Boolean).join(" — ");
  if (detailText) {
    fields.append(el("dt", "", ui("errorDetails")), el("dd", "error-detail", detailText));
  }
  panel.append(fields);

  if (onRetry) {
    const retry = el("button", "error-retry", ui("retry"));
    retry.type = "button";
    retry.addEventListener("click", onRetry);
    panel.append(retry);
  }
  return panel;
}

function clearExportError() {
  const container = $("#export-error");
  if (!container) return;
  container.hidden = true;
  container.replaceChildren();
}

function showExportError(error) {
  const container = $("#export-error");
  if (!container) return;
  container.replaceChildren(createErrorPanel(error, () => $("#export").click()));
  container.hidden = false;
}

function debounce(fn, delay) {
  let timer;
  return (...args) => {
    clearTimeout(timer);
    timer = setTimeout(() => fn(...args), delay);
  };
}

function randomSeed() {
  const bytes = new Uint8Array(6);
  crypto.getRandomValues(bytes);
  let value = 0n;
  for (const b of bytes) value = (value << 8n) | BigInt(b);
  return value.toString();
}

function validSeed(value) {
  if (!/^\d+$/.test(value)) return false;
  return BigInt(value) <= 18446744073709551615n;
}

function applyLocale() {
  const locale = state.locale;
  document.documentElement.lang = locale.htmlLang;
  document.title = ui("appTitle");
  for (const node of document.querySelectorAll("[data-i18n]")) {
    const key = node.dataset.i18n;
    if (locale.ui[key] !== undefined) node.textContent = locale.ui[key];
  }
}

function resetViews() {
  clearExportError();
  state.version++;
  state.tablePage = 1;
  state.tableVersion = 0;
  state.tableRequestId++;
  state.expanded.clear();
  state.galleryItems = [];
  state.galleryNextPage = 1;
  state.galleryVersion = 0;
  state.galleryLoading = false;
  state.galleryRequestId++;
  renderGalleryReset();
  window.scrollTo(0, 0);
}

function movieParams(page) {
  return new URLSearchParams({
    locale: state.locale.code,
    seed: state.seed,
    page: String(page),
    likes: String(state.likes),
    reviews: String(state.reviews),
  });
}

async function loadTablePage() {
  const version = state.version;
  const page = state.tablePage;
  const requestId = ++state.tableRequestId;
  const response = await fetch(`/api/movies?${movieParams(page)}`);
  if (!response.ok) throw new Error("movies request failed");
  const data = await response.json();
  if (version !== state.version || page !== state.tablePage || requestId !== state.tableRequestId) return;
  state.tableItems = data.items;
  state.tableVersion = version;
  state.expanded.clear();
  renderTable();
}

function disposeStages(root) {
  for (const stage of [...activeStages]) {
    if (root.contains(stage)) stage.destroyStage?.();
  }
}

function renderTable() {
  const body = $("#table-body");
  disposeStages(body);
  body.replaceChildren();
  for (const item of state.tableItems) {
    body.append(renderTableRow(item));
    body.append(renderDetailsRow(item));
  }
  $("#page-info").textContent = fmt(ui("page"), state.tablePage);
  $("#prev-page").disabled = state.tablePage <= 1;
}

function renderTableRow(item) {
  const row = el("tr", "data-row");
  row.dataset.index = item.index;
  row.append(
    el("td", "", item.index),
    el("td", "", item.title),
    el("td", "", item.actors.join(", ")),
    el("td", "", item.year),
    el("td", "", item.genre),
    el("td", "", ui(item.kind))
  );
  row.addEventListener("click", () => toggleDetails(item.index));
  return row;
}

function renderDetailsRow(item) {
  const row = el("tr", "details-row");
  row.dataset.details = item.index;
  const cell = el("td");
  cell.colSpan = 6;
  cell.append(renderDetails(item, true));
  row.append(cell);
  row.hidden = !state.expanded.has(item.index);
  return row;
}

function createTrailerStage(item, loadImmediately) {
  const stage = el("div", "stage");
  const img = el("img", "frame");
  img.alt = item.title;
  img.loading = "lazy";
  img.dataset.src = item.frameUrl;
  if (loadImmediately) img.src = item.frameUrl;

  const button = el("button", "play", ui("play"));
  button.type = "button";

  let activeController = null;
  let activeObjectUrl = null;

  const cleanup = () => {
    if (activeController) {
      activeController.abort();
      activeController = null;
    }
    const video = stage.querySelector("video");
    if (video) {
      video.pause();
      video.removeAttribute("src");
      video.load();
    }
    if (activeObjectUrl) {
      URL.revokeObjectURL(activeObjectUrl);
      activeObjectUrl = null;
    }
  };

  const reset = () => {
    cleanup();
    stage.replaceChildren(img, button);
  };

  const destroy = () => {
    cleanup();
    activeStages.delete(stage);
  };

  const showError = (error) => {
    cleanup();
    stage.replaceChildren(img, createErrorPanel(error, startPlayback));
  };

  const startPlayback = async () => {
    cleanup();
    const controller = new AbortController();
    activeController = controller;
    const loading = el("div", "trailer-status", ui("trailerLoading"));
    stage.replaceChildren(img, loading);
    try {
      const response = await fetch(item.trailerUrl, { signal: controller.signal });
      if (!response.ok) {
        const failure = await readErrorResponse(response);
        if (!controller.signal.aborted) showError(failure);
        return;
      }
      const blob = await response.blob();
      if (controller.signal.aborted) return;

      const objectUrl = URL.createObjectURL(blob);
      activeObjectUrl = objectUrl;
      const status = el("div", "trailer-status", ui("trailerLoading"));
      const video = document.createElement("video");
      video.controls = true;
      video.autoplay = true;
      video.playsInline = true;
      video.preload = "auto";
      const clearStatus = () => status.remove();
      video.addEventListener("playing", clearStatus);
      video.addEventListener("canplay", clearStatus);
      video.addEventListener("error", () => {
        if (!controller.signal.aborted) showError({ code: "TRAILER_PLAYBACK_ERROR" });
      });
      video.src = objectUrl;
      stage.replaceChildren(video, status);
      video.play().catch(() => {});
    } catch (failure) {
      if (failure?.name === "AbortError") return;
      showError({ code: "CONNECTION_ERROR" });
    }
  };

  button.addEventListener("click", startPlayback);
  stage.resetStage = reset;
  stage.destroyStage = destroy;
  activeStages.add(stage);
  reset();
  return stage;
}

function renderDetails(item, includeTrailer) {
  const container = el("div", "details");
  if (includeTrailer) container.append(createTrailerStage(item, false));
  if (item.kind === "series" && item.seasons?.length) {
    container.append(el("h4", "", ui("seasons")));
    const seasons = el("ul");
    for (const season of item.seasons) {
      seasons.append(el("li", "", fmt(ui("seasonLine"), season.number, season.year, season.episodes)));
    }
    container.append(seasons);
  }
  container.append(el("div", "likes-line", `${ui("likes")}: ${item.likes}`));
  container.append(el("h4", "", ui("reviews")));
  if (item.reviews.length === 0) {
    container.append(el("div", "muted", ui("noReviews")));
  } else {
    const list = el("ul");
    for (const review of item.reviews) {
      const li = el("li", "review");
      li.append(el("div", "review-meta", fmt(ui("reviewMeta"), review.author, review.rating)));
      li.append(el("div", "", review.text));
      list.append(li);
    }
    container.append(list);
  }
  return container;
}

function toggleDetails(index) {
  if (state.expanded.has(index)) state.expanded.delete(index);
  else state.expanded.add(index);
  const expanded = state.expanded.has(index);
  const detailsRow = $(`tr.details-row[data-details="${index}"]`);
  if (!detailsRow) return;
  detailsRow.hidden = !expanded;
  if (expanded) {
    const img = detailsRow.querySelector("img.frame");
    if (img && !img.getAttribute("src")) img.src = img.dataset.src;
  } else {
    const video = detailsRow.querySelector("video");
    if (video) {
      video.pause();
      video.removeAttribute("src");
      video.load();
    }
    detailsRow.querySelector(".stage")?.resetStage?.();
  }
}

function renderGalleryReset() {
  const grid = $("#gallery-grid");
  if (!grid) return;
  disposeStages(grid);
  grid.replaceChildren();
}

function renderGalleryAppend(items) {
  const grid = $("#gallery-grid");
  for (const item of items) grid.append(renderGalleryCard(item));
}

function renderGalleryCard(item) {
  const card = el("article", "card");
  card.dataset.index = item.index;
  card.append(createTrailerStage(item, true));
  card.append(el("div", "card-index", item.index));
  card.append(el("h3", "", item.title));
  card.append(el("p", "", item.actors.join(", ")));
  card.append(el("p", "", fmt(ui("metaLine"), item.year, item.genre, ui(item.kind))));

  const toggle = el("button", "details-toggle", ui("details"));
  toggle.type = "button";
  const detailsWrap = el("div");
  detailsWrap.hidden = true;
  detailsWrap.append(renderDetails(item));
  toggle.addEventListener("click", () => {
    detailsWrap.hidden = !detailsWrap.hidden;
    toggle.textContent = detailsWrap.hidden ? ui("details") : ui("hideDetails");
  });

  card.append(toggle, detailsWrap);
  return card;
}

async function loadGalleryPage() {
  if (state.galleryLoading) return;
  const version = state.version;
  const page = state.galleryNextPage;
  const requestId = ++state.galleryRequestId;
  state.galleryLoading = true;
  let succeeded = false;
  try {
    const response = await fetch(`/api/movies?${movieParams(page)}`);
    if (!response.ok) throw new Error("gallery request failed");
    const data = await response.json();
    if (version !== state.version || requestId !== state.galleryRequestId) return;
    state.galleryItems.push(...data.items);
    state.galleryNextPage = page + 1;
    state.galleryVersion = version;
    renderGalleryAppend(data.items);
    succeeded = true;
  } finally {
    if (requestId === state.galleryRequestId) {
      state.galleryLoading = false;
      if (succeeded) setTimeout(maybeLoadMoreGallery, 0);
    }
  }
}

function maybeLoadMoreGallery() {
  if (state.view !== "gallery" || state.galleryLoading) return;
  if (state.galleryVersion !== state.version) return;
  const sentinel = $("#gallery-sentinel");
  if (sentinel.getBoundingClientRect().top < window.innerHeight + 200) loadGalleryPage();
}

async function reload() {
  resetViews();
  if (state.view === "table") await loadTablePage();
  else await loadGalleryPage();
}

function setView(view) {
  state.view = view;
  $("#table-view").hidden = view !== "table";
  $("#gallery-view").hidden = view !== "gallery";
  $("#view-table").classList.toggle("active", view === "table");
  $("#view-gallery").classList.toggle("active", view === "gallery");
}

function bindEvents() {
  $("#locale").addEventListener("change", async (event) => {
    state.locale = state.locales.find((l) => l.code === event.target.value) ?? state.locales[0];
    applyLocale();
    await reload();
  });

  const seedInput = $("#seed");
  const onSeedChange = debounce(async () => {
    const value = seedInput.value.trim();
    seedInput.classList.toggle("invalid", !validSeed(value));
    if (!validSeed(value)) return;
    state.seed = value;
    await reload();
  }, 300);
  seedInput.addEventListener("input", onSeedChange);

  $("#random-seed").addEventListener("click", async () => {
    state.seed = randomSeed();
    seedInput.value = state.seed;
    seedInput.classList.remove("invalid");
    await reload();
  });

  const bindNumber = (selector, key) => {
    const input = $(selector);
    const handler = debounce(async () => {
      const value = Number.parseFloat(input.value);
      if (!Number.isFinite(value)) return;
      state[key] = Math.min(10, Math.max(0, value));
      await reload();
    }, 200);
    input.addEventListener("input", handler);
  };
  bindNumber("#likes", "likes");
  bindNumber("#reviews", "reviews");

  $("#prev-page").addEventListener("click", async () => {
    if (state.tablePage <= 1) return;
    state.tablePage--;
    state.expanded.clear();
    await loadTablePage();
  });

  $("#next-page").addEventListener("click", async () => {
    state.tablePage++;
    state.expanded.clear();
    await loadTablePage();
  });

  $("#export").addEventListener("click", async () => {
    const button = $("#export");
    if (button.disabled) return;
    const page = state.tablePage;
    button.disabled = true;
    button.textContent = ui("exporting");
    clearExportError();
    try {
      const params = new URLSearchParams({
        locale: state.locale.code,
        seed: state.seed,
        page: String(page),
        likes: String(state.likes),
        reviews: String(state.reviews),
      });
      const response = await fetch(`/api/export?${params}`);
      if (!response.ok) {
        showExportError(await readErrorResponse(response));
        return;
      }
      const blob = await response.blob();
      const disposition = response.headers.get("Content-Disposition") || "";
      const extended = /filename\*=UTF-8''([^;]+)/i.exec(disposition);
      const match = /filename="?([^";]+)"?/i.exec(disposition);
      let fileName = extended ? extended[1] : match ? match[1] : fmt(ui("exportFileName"), page);
      try {
        fileName = decodeURIComponent(fileName);
      } catch {}
      const url = URL.createObjectURL(blob);
      const link = document.createElement("a");
      link.href = url;
      link.download = fileName;
      document.body.append(link);
      link.click();
      link.remove();
      setTimeout(() => URL.revokeObjectURL(url), 10000);
    } catch {
      showExportError({ code: "CONNECTION_ERROR" });
    } finally {
      button.disabled = false;
      button.textContent = ui("export");
    }
  });

  $("#view-table").addEventListener("click", async () => {
    if (state.view === "table") return;
    setView("table");
    if (state.tableVersion !== state.version) await loadTablePage();
  });

  $("#view-gallery").addEventListener("click", async () => {
    if (state.view === "gallery") return;
    setView("gallery");
    if (state.galleryVersion !== state.version) {
      state.galleryItems = [];
      state.galleryNextPage = 1;
      renderGalleryReset();
      await loadGalleryPage();
    }
  });

  const observer = new IntersectionObserver(
    (entries) => {
      if (entries.some((entry) => entry.isIntersecting)) maybeLoadMoreGallery();
    },
    { rootMargin: "200px" }
  );
  observer.observe($("#gallery-sentinel"));
}

async function init() {
  const response = await fetch("/api/locales");
  state.locales = await response.json();
  state.locale = state.locales.find((l) => l.isDefault) ?? state.locales[0];
  state.seed = randomSeed();

  const select = $("#locale");
  for (const locale of state.locales) {
    const option = el("option", "", locale.displayName);
    option.value = locale.code;
    select.append(option);
  }
  select.value = state.locale.code;
  $("#seed").value = state.seed;

  applyLocale();
  bindEvents();
  setView("table");
  await loadTablePage();
}

init();
