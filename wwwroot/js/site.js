const state = {
  locales: [],
  locale: null,
  seed: "",
  likes: 5,
  reviews: 3,
  tablePage: 1,
  tableItems: [],
  expanded: new Set(),
  requestId: 0,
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
  $("#prev-page").textContent = ui("prev");
  $("#next-page").textContent = ui("next");
}

function resetViews() {
  state.tablePage = 1;
  state.expanded.clear();
  state.requestId++;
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
  const requestId = ++state.requestId;
  const response = await fetch(`/api/movies?${movieParams(state.tablePage)}`);
  if (!response.ok) throw new Error("movies request failed");
  const data = await response.json();
  if (requestId !== state.requestId) return;
  state.tableItems = data.items;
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
    el("td", "", ui("movie"))
  );
  row.addEventListener("click", () => toggleDetails(item.index));
  return row;
}

function renderDetailsRow(item) {
  const row = el("tr", "details-row");
  row.dataset.details = item.index;
  const cell = el("td");
  cell.colSpan = 6;
  cell.append(renderDetails(item));
  row.append(cell);
  row.hidden = !state.expanded.has(item.index);
  return row;
}

function renderDetails(item) {
  const container = el("div", "details");
  container.append(el("div", "likes-line", `${ui("likes")}: ${item.likes}`));
  container.append(el("h4", "", ui("reviews")));
  if (item.reviews.length === 0) {
    container.append(el("div", "muted", ui("noReviews")));
  } else {
    const list = el("ul");
    for (const review of item.reviews) {
      const li = el("li", "review");
      li.append(el("div", "review-meta", `${review.author} — ${review.rating}/10`));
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
  const detailsRow = $(`tr.details-row[data-details="${index}"]`);
  if (detailsRow) detailsRow.hidden = !state.expanded.has(index);
}

async function reload() {
  resetViews();
  await loadTablePage();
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
  await loadTablePage();
}

init();
