import { apiClient } from "@/shared/api/axios-instance";

import type {
  CreateLocationDto,
  GetLocationResponse,
  GetLocationsRequest,
  LocationListItemDto,
  UpdateLocationDto,
} from "./types";

import type { ApiEnvelope, PagedResult } from "@/shared/types";

export const LocationsApi = {
  getAll: async (): Promise<LocationListItemDto[]> => {
    const pageSize = 100;
    const locations: LocationListItemDto[] = [];
    let page = 1;
    let totalCount = 0;

    do {
      const result = await LocationsApi.getLocations({ page, pageSize });
      locations.push(...result.items);
      totalCount = result.totalCount;
      page += 1;
    } while (locations.length < totalCount);

    return locations;
  },

  createLocation: async (location: CreateLocationDto): Promise<string> => {
    const response = await apiClient.post<ApiEnvelope<string>>(
      "/locations",
      location,
    );

    if (response.data.isError || response.data.result === null) {
      throw new Error(
        response.data.errors?.[0]?.message ?? "Не удалось создать локацию",
      );
    }

    return response.data.result;
  },

  updateLocation: async (
    id: string,
    location: UpdateLocationDto,
  ): Promise<void> => {
    const response = await apiClient.put<ApiEnvelope<boolean>>(
      `/locations/${id}`,
      location,
    );

    if (response.data.isError || response.data.result !== true) {
      throw new Error(
        response.data.errors?.[0]?.message ?? "Не удалось изменить локацию",
      );
    }
  },

  deleteLocation: async (id: string): Promise<void> => {
    const response = await apiClient.delete<ApiEnvelope<boolean>>(
      `/locations/${id}`,
    );

    if (response.data.isError || response.data.result !== true) {
      throw new Error(
        response.data.errors?.[0]?.message ?? "Не удалось удалить локацию",
      );
    }
  },

  getLocations: async (
    params: GetLocationsRequest,
  ): Promise<PagedResult<LocationListItemDto>> => {
    const queryParams = new URLSearchParams();
    if (params.search) {
      queryParams.set("search", params.search);
    }
    if (
      params.minDepartmentCount !== undefined &&
      params.minDepartmentCount !== null
    ) {
      queryParams.set(
        "minDepartmentCount",
        params.minDepartmentCount.toString(),
      );
    }
    if (params.sortBy) {
      queryParams.set("sortBy", params.sortBy);
    }
    if (params.sortDir) {
      queryParams.set("sortDir", params.sortDir);
    }
    if (params.page !== undefined && params.page !== null) {
      queryParams.set("page", params.page.toString());
    }
    if (params.pageSize !== undefined && params.pageSize !== null) {
      queryParams.set("pageSize", params.pageSize.toString());
    }

    const response = await apiClient.get<
      ApiEnvelope<PagedResult<LocationListItemDto>>
    >(`/locations?${queryParams.toString()}`);

    if (response.data.isError || response.data.result === null) {
      throw new Error(
        response.data.errors?.[0]?.message ?? "Не удалось получить локации",
      );
    }

    return response.data.result;
  },

  getLocationById: async (id: string): Promise<GetLocationResponse> => {
    const response = await apiClient.get<ApiEnvelope<GetLocationResponse>>(
      `/locations/${id}`,
    );

    if (response.data.isError || response.data.result === null) {
      throw new Error(
        response.data.errors?.[0]?.message ?? "Не удалось получить локацию",
      );
    }

    return response.data.result;
  },
};
