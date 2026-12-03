import AppRoutes from "./routes/AppRoutes";
import { useSyncExternalStore } from "react";
import NotificationProvider from "./components/NotificationProvider";
import { getSessionToken, subscribeSession } from "./services/session";

function App() {
  const token = useSyncExternalStore(subscribeSession, getSessionToken);
  return (
    <NotificationProvider key={token} token={token}>
      <AppRoutes />
    </NotificationProvider>
  );
}

export default App;
