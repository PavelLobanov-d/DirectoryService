export const instant = false;

import PositionDetails from "./position-details";

export default async function PositionDetailsPage({
  params,
  searchParams,
}: {
  params: Promise<{ id: string }>;
  searchParams: Promise<{ includeDeleted?: string | string[] }>;
}) {
  const [{ id }, { includeDeleted }] = await Promise.all([
    params,
    searchParams,
  ]);
  const shouldIncludeDeleted = includeDeleted === "true";

  return (
    <PositionDetails
      key={`${id}:${shouldIncludeDeleted}`}
      id={id}
      initialIncludeDeleted={shouldIncludeDeleted}
    />
  );
}
