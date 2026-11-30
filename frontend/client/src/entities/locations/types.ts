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
  departmentIds: string[];
};
