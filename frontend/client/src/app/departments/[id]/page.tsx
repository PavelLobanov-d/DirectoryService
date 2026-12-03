export const instant = false;

import DepartmentDetails from "./department-details";

export default async function DepartmentDetailsPage({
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
    <DepartmentDetails
      key={`${id}:${shouldIncludeDeleted}`}
      id={id}
      initialIncludeDeleted={shouldIncludeDeleted}
    />
  );
}
