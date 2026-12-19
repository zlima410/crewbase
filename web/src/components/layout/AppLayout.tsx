import { Link, NavLink, Outlet, useLocation } from "react-router-dom";
import { LogOut } from "lucide-react";
import { ErrorBoundary } from "../ErrorBoundary";
import { Button } from "../ui/button";
import { useAuth } from "../../auth/useAuth";
import { useMe } from "../../api/me";
import { cn } from "../../lib/utils";
import { BrandMark } from "./BrandMark";
import { NAV_ITEMS } from "./navItems";
import { ThemeToggle } from "./ThemeToggle";

/**
 * Field-service layout: a sidebar on desktop (like Jobber and Housecall Pro) and a
 * thumb-reach bottom tab bar on phones, so the crew never has to hunt for a menu.
 */
export function AppLayout() {
  const location = useLocation();

  return (
    <div className="bg-background text-foreground min-h-dvh md:grid md:grid-cols-[15rem_1fr]">
      <Sidebar />
      <div className="flex min-w-0 flex-col">
        <MobileHeader />
        <main className="mx-auto w-full max-w-6xl flex-1 p-4 pb-24 md:p-8 md:pb-8">
          <ErrorBoundary resetKey={location.pathname}>
            <Outlet />
          </ErrorBoundary>
        </main>
      </div>
      <BottomNav />
    </div>
  );
}

function Sidebar() {
  const { signOut } = useAuth();
  const me = useMe();

  return (
    <aside className="bg-sidebar sticky top-0 hidden h-dvh flex-col border-r md:flex">
      <Link to="/schedule" className="px-5 py-5">
        <BrandMark />
      </Link>
      <nav aria-label="Main" className="flex-1 space-y-1 px-3">
        {NAV_ITEMS.map(({ to, label, icon: Icon }) => (
          <NavLink
            key={to}
            to={to}
            className={({ isActive }) =>
              cn(
                "flex items-center gap-3 rounded-md px-3 py-2 text-sm font-medium transition-colors",
                isActive
                  ? "bg-primary/10 text-primary"
                  : "text-muted-foreground hover:bg-muted hover:text-foreground",
              )
            }
          >
            <Icon className="size-4" aria-hidden />
            {label}
          </NavLink>
        ))}
      </nav>
      <div className="space-y-1 border-t p-3">
        {me.data && (
          <div className="px-3 pb-2">
            <p className="truncate text-sm font-medium">
              {me.data.firstName} {me.data.lastName}
            </p>
            <p className="text-muted-foreground truncate text-xs">{me.data.email}</p>
          </div>
        )}
        <ThemeToggle withLabel />
        <Button variant="ghost" className="w-full justify-start" onClick={signOut}>
          <LogOut className="size-4" aria-hidden />
          Sign out
        </Button>
      </div>
    </aside>
  );
}

function MobileHeader() {
  const { signOut } = useAuth();

  return (
    <header className="bg-background/90 sticky top-0 z-30 flex items-center justify-between border-b px-4 py-2 pt-[max(0.5rem,env(safe-area-inset-top))] backdrop-blur md:hidden">
      <Link to="/schedule">
        <BrandMark />
      </Link>
      <div className="flex items-center gap-1">
        <ThemeToggle />
        <Button variant="ghost" size="icon" aria-label="Sign out" onClick={signOut}>
          <LogOut className="size-4" aria-hidden />
        </Button>
      </div>
    </header>
  );
}

function BottomNav() {
  return (
    <nav
      aria-label="Main"
      className="bg-background/95 fixed inset-x-0 bottom-0 z-30 grid grid-cols-4 border-t pb-[env(safe-area-inset-bottom)] backdrop-blur md:hidden"
    >
      {NAV_ITEMS.map(({ to, label, icon: Icon }) => (
        <NavLink
          key={to}
          to={to}
          className={({ isActive }) =>
            cn(
              "flex flex-col items-center gap-0.5 py-2 text-[11px] font-medium",
              isActive ? "text-primary" : "text-muted-foreground",
            )
          }
        >
          <Icon className="size-5" aria-hidden />
          {label}
        </NavLink>
      ))}
    </nav>
  );
}
