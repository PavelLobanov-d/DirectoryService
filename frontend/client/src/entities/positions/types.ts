export type CreatePositionMatrixDto = {
  name: string;
  slug: string;
  parentPositionMatrixId: string | null;
};

export type UpdatePositionMatrixDto = {
  newName: string | null;
  newSlug: string | null;
};

export type RenamePositionDto = {
  newName: string;
};

export type ChangePositionMatrixParentDto = {
  parentId: string | null;
};

export type ChangePositionMatrixParentResponse = {
  id: string;
  parentId: string | null;
  path: string;
  depth: number;
  updatedAt: string;
};

export type GetPositionMatrixResponse = {
  id: string;
  name: string;
  path: string;
  parentId: string | null;
  deletedAt: string | null;
  childsIds: string[];
};

export type PositionMatrixAncestorResponse = {
  id: string;
  name: string;
  path: string;
  depth: number;
};

export type PositionMatrixTreeSearchItemResponse = {
  id: string;
  name: string;
  path: string;
  depth: number;
  hasChildren: boolean;
  childrenCount: number;
  ancestors: PositionMatrixAncestorResponse[];
};

export type GetPositionsMatrixRequest = {
  search?: string | null;
  sortBy?: string | null;
  sortDir?: string | null;
  page?: number | null;
  pageSize?: number | null;
  isDeleted?: boolean | null;
};
