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
  childsIds: string[];
};
