export const instant = false;

import LocationDetails from "./location-details";

export default async function LocationDetailsPage({
  params,
  searchParams,
}: {
  params: Promise<{ id: string }>;
  searchParams: Promise<{ isDeleted?: string | string[] }>;
}) {
  const { isDeleted } = await searchParams;
  return <LocationDetails params={params} isDeleted={isDeleted === "true"} />;
}
