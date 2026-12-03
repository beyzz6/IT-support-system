import { Link, useNavigate, useLocation } from "react-router-dom";
import { useEffect, useRef, useState } from "react";
import api from "../services/api";
import NotificationBell from "./NotificationBell";
import { getSessionToken, setSessionToken } from "../services/session";
import ThemeToggle from "./ThemeToggle";

const workspace = [
  ["/dashboard", "Dashboard", "grid-1x2"],
  ["/incidents", "Incidents", "inbox"],
  ["/create-incident", "Report Incident", "plus-circle"],
  ["/notifications", "Notifications", "bell"],
];
const management = [
  ["/users", "Users", "people"],
  ["/departments", "Departments", "building"],
  ["/analytics", "Analytics", "bar-chart"],
  ["/sla", "SLA Management", "stopwatch"],
  ["/reports", "Reports", "file-earmark-bar-graph"],
];
const aliases = { "/tickets": "/incidents", "/create-ticket": "/create-incident" };

function Sidebar({ admin, activePath, onNavigate }) {
  const groups = admin ? [["Workspace", workspace], ["Management", management]] : [["Workspace", workspace]];
  return (
    <>
      <Link className="workspace-brand" to="/dashboard" onClick={onNavigate} aria-label="IT Incident Center dashboard">
        <span className="workspace-brand-mark"><i className="bi bi-shield-check" aria-hidden="true" /></span>
        <span className="sidebar-copy">IT Incident Center</span>
      </Link>
      <nav aria-label="Main navigation" className="sidebar-nav">
        {groups.map(([group, links]) => (
          <div className="sidebar-group" key={group}>
            <p className="sidebar-label sidebar-copy">{group}</p>
            {links.map(([path, label, icon]) => (
              <Link key={path} className="sidebar-link" to={path} onClick={onNavigate}
                aria-current={activePath === path ? "page" : undefined} aria-label={label} title={label}>
                <i className={`bi bi-${icon}`} aria-hidden="true" />
                <span className="sidebar-copy">{label}</span>
              </Link>
            ))}
          </div>
        ))}
      </nav>
    </>
  );
}

export default function Navbar() {
  const navigate = useNavigate();
  const location = useLocation();
  const [user, setUser] = useState(null);
  const [collapsed, setCollapsed] = useState(() => localStorage.getItem("workspace-sidebar") === "collapsed");
  const drawer = useRef(null);

  useEffect(() => {
    const token = getSessionToken();
    const controller = new AbortController();
    api.get("/Incident/me", { signal: controller.signal })
      .then(({ data }) => {
        if (!controller.signal.aborted && getSessionToken() === token) setUser(data);
      })
      .catch((error) => {
        if (!controller.signal.aborted && error.response?.status === 401 && getSessionToken() === token) {
          setSessionToken(null);
          navigate("/login", { replace: true });
        }
      });
    return () => controller.abort();
  }, [navigate]);

  useEffect(() => {
    const desktop = window.matchMedia("(min-width: 992px)");
    const closeOnDesktop = (event) => { if (event.matches) drawer.current?.close(); };
    desktop.addEventListener("change", closeOnDesktop);
    return () => desktop.removeEventListener("change", closeOnDesktop);
  }, []);

  const activePath = aliases[location.pathname] ?? location.pathname;
  const isAdmin = user?.role === "Admin";
  const managementPath = management.find(([path]) => path === activePath);
  const page = managementPath?.[1] ?? workspace.find(([path]) => path === activePath)?.[1];
  const name = user?.fullName || user?.email;

  return (
    <>
      <a className="skip-link visually-hidden-focusable" href="#workspace-content">Skip to content</a>
      <aside className="workspace-sidebar" data-collapsed={collapsed} id="desktop-navigation">
        <Sidebar admin={isAdmin} activePath={activePath} />
      </aside>
      <dialog ref={drawer} className="workspace-drawer" id="mobile-navigation" aria-label="Workspace navigation"
        onClick={(event) => { if (event.target === event.currentTarget) drawer.current?.close(); }}>
        <div className="workspace-drawer-content">
          <button type="button" className="icon-button drawer-close" aria-label="Close navigation" onClick={() => drawer.current?.close()}>
            <i className="bi bi-x-lg" aria-hidden="true" />
          </button>
          <Sidebar admin={isAdmin} activePath={activePath} onNavigate={() => drawer.current?.close()} />
        </div>
      </dialog>
      <header className="workspace-header">
        <div className="workspace-header-start">
          <button type="button" className="icon-button desktop-navigation-toggle" aria-controls="desktop-navigation"
            aria-expanded={!collapsed} aria-label={collapsed ? "Expand sidebar" : "Collapse sidebar"} onClick={() => {
              localStorage.setItem("workspace-sidebar", collapsed ? "expanded" : "collapsed");
              setCollapsed(!collapsed);
            }}>
            <i className="bi bi-layout-sidebar" aria-hidden="true" />
          </button>
          <button type="button" className="icon-button mobile-navigation-toggle" aria-haspopup="dialog"
            aria-controls="mobile-navigation" aria-label="Open navigation" onClick={() => drawer.current?.showModal()}>
            <i className="bi bi-list" aria-hidden="true" />
          </button>
          <nav className="workspace-breadcrumb" aria-label="Breadcrumb">
            <Link to="/dashboard">{managementPath ? "Management" : "Workspace"}</Link>
            <i className="bi bi-chevron-right" aria-hidden="true" />
            <span aria-current="page">{page}</span>
          </nav>
        </div>
        <div className="workspace-header-actions">
          <ThemeToggle />
          <NotificationBell />
          {name && (
            <div className="workspace-profile" title={`${name} · ${user.role}`}>
              <span className="workspace-avatar" aria-hidden="true">{name.charAt(0).toUpperCase()}</span>
              <div className="workspace-profile-copy">
                <strong>{name}</strong>
                <span>{user.role}</span>
              </div>
            </div>
          )}
          <button type="button" className="icon-button sign-out-button" title="Sign out" aria-label="Sign out" onClick={() => {
            setSessionToken(null);
            navigate("/login");
          }}>
            <i className="bi bi-box-arrow-right" aria-hidden="true" />
            <span>Sign out</span>
          </button>
        </div>
      </header>
    </>
  );
}
