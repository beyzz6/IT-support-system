export const getSessionToken = () => localStorage.getItem("token");

export function setSessionToken(token) {
  if (token) localStorage.setItem("token", token);
  else localStorage.removeItem("token");
  window.dispatchEvent(new Event("session-changed"));
}

export function subscribeSession(callback) {
  window.addEventListener("session-changed", callback);
  window.addEventListener("storage", callback);
  return () => {
    window.removeEventListener("session-changed", callback);
    window.removeEventListener("storage", callback);
  };
}
