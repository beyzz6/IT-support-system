import { useEffect, useRef } from "react";

export default function AppDialog({ titleId, onClose, className = "", children }) {
  const dialog = useRef(null);
  useEffect(() => {
    const element = dialog.current;
    const trigger = document.activeElement;
    element.showModal();
    return () => {
      element.close();
      // React can detach a dialog before the browser restores its previous focus.
      queueMicrotask(() => {
        if (!element.isConnected && trigger instanceof HTMLElement && trigger.isConnected) {
          trigger.focus({ preventScroll: true });
        }
      });
    };
  }, []);
  return (
    <dialog ref={dialog} className={`app-dialog ${className}`} aria-labelledby={titleId} onCancel={(event) => {
      event.preventDefault();
      onClose();
    }}>
      {children}
    </dialog>
  );
}
