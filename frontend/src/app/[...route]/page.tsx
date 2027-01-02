import { notFound } from "next/navigation";
import { Portal } from "@/features/portal";
import { isKnownAppRoute } from "@/lib/routes";

export default async function Page({
  params,
}: {
  params: Promise<{ route: string[] }>;
}) {
  const { route } = await params;
  if (!isKnownAppRoute(route)) {
    notFound();
  }
  return <Portal />;
}
