import { useSyncExternalStore } from "react";
import { getTheme, subscribeTheme, toggleTheme } from "../services/theme";

export default function ThemeToggle() {
  const theme = useSyncExternalStore(subscribeTheme, getTheme);
  const label = theme === "dark" ? "Switch to light mode" : "Switch to dark mode";
  return (
    <button type="button" className="icon-button" aria-label={label} title={label} onClick={toggleTheme}>
      <i className={theme === "dark" ? "bi bi-sun" : "bi bi-moon-stars"} aria-hidden="true" />
    </button>
  );
}
