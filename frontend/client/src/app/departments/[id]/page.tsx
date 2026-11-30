export const instant = false;

import DepartmentDetails from "./department-details";

export default function DepartmentDetailsPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  return <DepartmentDetails params={params} />;
}
