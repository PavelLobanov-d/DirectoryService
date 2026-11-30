export const instant = false;

import PositionDetails from "./position-details";

export default function PositionDetailsPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  return <PositionDetails params={params} />;
}
