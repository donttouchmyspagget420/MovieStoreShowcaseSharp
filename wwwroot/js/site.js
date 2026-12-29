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

function renderTable() {
  const body = $("#table-body");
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

  const reset = () => {
    stage.replaceChildren(img, button);
  };

  button.addEventListener("click", () => {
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
      stage.replaceChildren(el("div", "trailer-status error", ui("trailerError")));
    });
    video.src = item.trailerUrl;
    stage.replaceChildren(video, status);
    video.play().catch(() => {});
  });

  stage.resetStage = reset;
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
  if (grid) grid.replaceChildren();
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
    try {
      const params = new URLSearchParams({
        locale: state.locale.code,
        seed: state.seed,
        page: String(page),
        likes: String(state.likes),
        reviews: String(state.reviews),
      });
      const response = await fetch(`/api/export?${params}`);
      if (!response.ok) throw new Error("export failed");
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
    } catch (error) {
      console.error(error);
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
