import { apiClient } from "@/shared/api/axios-instance";

import type {
  CreateLocationDto,
  GetLocationResponse,
  GetLocationsRequest,
  LocationListItemDto,
  UpdateLocationDto,
} from "./types";
import { MediaFilesApi } from "@/entities/media/api";

import type { ApiEnvelope, PagedResult } from "@/shared/types";

export const LocationsApi = {
  getAll: async (): Promise<LocationListItemDto[]> => {
    const pageSize = 100;
    const locations: LocationListItemDto[] = [];
    let page = 1;
    let totalCount = 0;

    do {
      const result = await LocationsApi.getLocations({
        sortBy: "name",
        sortDir: "asc",
        page,
        pageSize,
      });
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

  restoreLocation: async (id: string): Promise<void> => {
    const response = await apiClient.post<ApiEnvelope<boolean>>(
      `/locations/${id}/restore`,
    );

    if (response.data.isError || response.data.result !== true) {
      throw new Error(
        response.data.errors?.[0]?.message ?? "Не удалось восстановить локацию",
      );
    }
  },

  attachImage: async (id: string, mediaAssetId: string): Promise<void> => {
    const response = await apiClient.post<ApiEnvelope<unknown>>(
      `/locations/${id}/attachments`,
      { mediaAssetId, kind: "OfficePhoto" },
    );

    if (response.data.isError || response.data.result === null) {
      throw new Error(
        response.data.errors?.[0]?.message ?? "Не удалось прикрепить изображение",
      );
    }
  },

  uploadImage: async (id: string, file: File): Promise<void> => {
    const mediaAssetId = await MediaFilesApi.uploadOfficePhoto(file, id);
    await LocationsApi.attachImage(id, mediaAssetId);
  },

  replaceAttachment: async (
    locationId: string,
    attachmentId: string,
    mediaAssetId: string,
  ): Promise<void> => {
    const response = await apiClient.put<ApiEnvelope<boolean>>(
      `/locations/${locationId}/attachments/${attachmentId}`,
      { mediaAssetId },
    );

    if (response.data.isError || response.data.result !== true) {
      throw new Error(
        response.data.errors?.[0]?.message ??
          "Не удалось заменить изображение",
      );
    }
  },

  replaceImage: async (
    locationId: string,
    attachmentId: string,
    file: File,
  ): Promise<void> => {
    const mediaAssetId = await MediaFilesApi.uploadOfficePhoto(file, locationId);
    await LocationsApi.replaceAttachment(locationId, attachmentId, mediaAssetId);
  },

  deleteAttachment: async (
    locationId: string,
    attachmentId: string,
  ): Promise<void> => {
    const response = await apiClient.delete<ApiEnvelope<boolean>>(
      `/locations/${locationId}/attachments/${attachmentId}`,
    );

    if (response.data.isError || response.data.result !== true) {
      throw new Error(
        response.data.errors?.[0]?.message ?? "Не удалось удалить изображение",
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
    params.departmentIds?.forEach((departmentId) => {
      queryParams.append("departmentIds", departmentId);
    });
    if (params.isDeleted !== undefined && params.isDeleted !== null) {
      queryParams.set("isDeleted", params.isDeleted.toString());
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

  getLocationById: async (
    id: string,
    isDeleted = false,
  ): Promise<GetLocationResponse> => {
    const query = isDeleted ? "?isDeleted=true" : "";
    const response = await apiClient.get<ApiEnvelope<GetLocationResponse>>(
      `/locations/${id}${query}`,
    );

    if (response.data.isError || response.data.result === null) {
      throw new Error(
        response.data.errors?.[0]?.message ?? "Не удалось получить локацию",
      );
    }

    return response.data.result;
  },
};
