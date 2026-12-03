const preference = window.matchMedia("(prefers-color-scheme: dark)");
const changes = new EventTarget();
const storageKey = "workspace-theme";

export function getTheme() {
  return document.documentElement.dataset.bsTheme;
}

function applyTheme(theme) {
  document.documentElement.dataset.bsTheme = theme;
  changes.dispatchEvent(new Event("change"));
}

function loadTheme() {
  const saved = localStorage.getItem(storageKey);
  applyTheme(saved === "light" || saved === "dark" ? saved : preference.matches ? "dark" : "light");
}

export function subscribeTheme(listener) {
  changes.addEventListener("change", listener);
  return () => changes.removeEventListener("change", listener);
}

export function toggleTheme() {
  const theme = getTheme() === "dark" ? "light" : "dark";
  localStorage.setItem(storageKey, theme);
  applyTheme(theme);
}

loadTheme();
preference.addEventListener("change", loadTheme);
window.addEventListener("storage", (event) => {
  if (event.key === storageKey || event.key === null) loadTheme();
});
