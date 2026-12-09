export type CreateLocationDto = {
  name: string;
  address: string;
};

export type UpdateLocationDto = {
  newName: string | null;
  newAddress: string | null;
};

export type GetLocationsRequest = {
  search?: string | null;
  minDepartmentCount?: number | null;
  departmentIds?: string[] | null;
  isDeleted?: boolean | null;
  sortBy?: string | null;
  sortDir?: string | null;
  page?: number | null;
  pageSize?: number | null;
};

export type LocationListItemDto = {
  id: string;
  name: string;
  address: string;
  createdAt: string;
  deletedAt: string | null;
  departmentCount: number;
};

export type GetLocationsByDepartmentsCount = {
  id: string;
  name: string;
  address: string;
  departmentCount: number;
};

export type GetLocationResponse = {
  id: string;
  name: string;
  address: string;
  createdAt: string;
  deletedAt: string | null;
  departmentIds: string[];
  attachments: LocationAttachmentResponse[];
};

export type LocationAttachmentResponse = {
  id: string;
  mediaAssetId: string;
  kind: string;
  fileName: string;
  contentType: string;
  sizeBytes: number;
  purpose: string;
  attachedAt: string;
  updatedAt: string;
  availability: "Available" | "NoContentUrl" | "Missing" | "Unavailable";
  isMetadataStale: boolean;
  contentUrl: string | null;
  contentUrlExpiresAtUtc: string | null;
};
