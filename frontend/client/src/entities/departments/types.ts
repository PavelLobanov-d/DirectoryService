export type CreateDepartmentDto = {
  name: string;
  slug: string;
  parentDepartmentId: string | null;
  chiefPositionMatrixId: string;
  locationsId: string[];
};

export type UpdateDepartmentDto = {
  newName: string | null;
  newSlug: string | null;
};

export type ChangeDepartmentParentDto = {
  parentId: string | null;
};

export type ChangeDepartmentParentResponse = {
  id: string;
  parentId: string | null;
  path: string;
  depth: number;
  updatedAt: string;
};

export type GetDepartmentResponse = {
  id: string;
  chiefPositionId: string | null;
  path: string;
  name: string;
  parentId: string | null;
  deletedAt: string | null;
  childsIds: string[] | null;
  locationsIds: string[] | null;
  positionsIds: string[] | null;
};

export type GetDepartmentsResponse = {
  items: GetDepartmentResponse[];
  totalCount: number;
};

export type DepartmentTreeItemResponse = {
  id: string;
  name: string;
  path: string;
  depth: number;
  hasChildren: boolean;
  childrenCount: number;
  deletedAt: string | null;
  updatedAt: string | null;
};

export type DepartmentAncestorResponse = {
  id: string;
  name: string;
  path: string;
  depth: number;
};

export type DepartmentTreeSearchItemResponse = {
  id: string;
  name: string;
  path: string;
  depth: number;
  hasChildren: boolean;
  childrenCount: number;
  ancestors: DepartmentAncestorResponse[];
  deletedAt: string | null;
  updatedAt: string | null;
};