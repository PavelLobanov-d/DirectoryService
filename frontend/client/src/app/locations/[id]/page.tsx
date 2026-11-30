export const instant = false;

import LocationDetails from "./location-details";

export default function LocationDetailsPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  return <LocationDetails params={params} />;
}
