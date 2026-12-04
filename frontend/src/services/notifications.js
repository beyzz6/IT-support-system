import axios from "axios";
import { createContext, useContext } from "react";
import api from "./api";
import { getSessionToken, setSessionToken } from "./session";

const client = axios.create({ baseURL: api.defaults.baseURL });
export const notificationHubUrl = new URL("/hubs/notifications", new URL(api.defaults.baseURL, window.location.origin)).href;
export const NotificationsContext = createContext(null);
export const useNotifications = () => useContext(NotificationsContext);

export async function notificationRequest(token, method, path = "", options = {}) {
  try {
    return (await client.request({
      ...options, method, url: "/Notifications" + path, headers: { Authorization: `Bearer ${token}` },
    })).data;
  } catch (error) {
    if (error.response?.status === 401 && getSessionToken() === token) setSessionToken(null);
    throw error;
  }
}
