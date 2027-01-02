const knownSections = new Set([
  "dashboard",
  "students",
  "activities",
  "certificates",
  "class-requests",
  "notices",
  "feedback",
  "ai-usage",
  "labor-report",
  "corrections",
  "audit-logs",
  "registrations",
  "recommendations",
  "profile",
  "chat",
]);

const detailSections = new Set([
  "activities",
  "students",
  "class-requests",
  "certificates",
]);

/**
 * Validates whether a catch-all App Router path corresponds to a known portal or login route.
 * Unknown URLs return false so the catch-all page emits a true HTTP 404 via Next.js notFound().
 */
export function isKnownAppRoute(segments: string[]): boolean {
  if (segments.length === 0) return true;
  if (segments.length === 1) {
    return segments[0] === "login" || segments[0] === "student" || segments[0] === "admin";
  }

  const [role, section, id, action] = segments;
  if (role !== "student" && role !== "admin") return false;
  if (segments.length > 4) return false;
  if (!section || !knownSections.has(section)) return false;

  if (segments.length === 2) return true;

  if (!detailSections.has(section) || !id) return false;
  if (segments.length === 3) return true;

  if (id === "new") return false;
  if (section === "activities" && (action === "registrations" || action === "edit")) return true;
  if ((section === "students" || section === "class-requests") && action === "edit") return true;
  return false;
}
