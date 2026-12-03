import { useEffect, useState } from "react";
import api from "./api";

export default function useDepartments(enabled = true) {
  const [departments, setDepartments] = useState([]);

  useEffect(() => {
    if (!enabled) return;
    const controller = new AbortController();
    api.get("/Department", { signal: controller.signal })
      .then(({ data }) => {
        if (!controller.signal.aborted) setDepartments(data);
      })
      .catch(() => {});
    return () => controller.abort();
  }, [enabled]);

  return departments;
}
