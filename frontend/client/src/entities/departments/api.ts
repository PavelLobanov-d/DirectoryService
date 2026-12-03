import { apiClient } from "@/shared/api/axios-instance";
import type { ApiEnvelope } from "@/shared/types";
import type {
  ChangeDepartmentParentDto,
  ChangeDepartmentParentResponse,
  CreateDepartmentDto,
  GetDepartmentResponse,
  DepartmentAncestorResponse,
  DepartmentTreeItemResponse,
  DepartmentTreeSearchItemResponse,
  UpdateDepartmentDto,
} from "./types";

function getResult<T>(envelope: ApiEnvelope<T>, fallbackMessage: string): T {
  if (envelope.isError || envelope.result === null) {
    throw new Error(envelope.errors?.[0]?.message ?? fallbackMessage);
  }

  return envelope.result;
}

export const DepartmentsApi = {
  createDepartment: async (
    department: CreateDepartmentDto,
  ): Promise<void> => {
    const response = await apiClient.post<ApiEnvelope<unknown>>(
      "/departments",
      department,
    );

    getResult(response.data, "Не удалось создать департамент");
  },

  updateDepartment: async (
    departmentId: string,
    department: UpdateDepartmentDto,
  ): Promise<void> => {
    const response = await apiClient.put<ApiEnvelope<boolean>>(
      `/departments/${departmentId}`,
      department,
    );

    if (response.data.isError || response.data.result !== true) {
      throw new Error(
        response.data.errors?.[0]?.message ??
          "Не удалось изменить департамент",
      );
    }
  },

  deleteDepartment: async (departmentId: string): Promise<void> => {
    const response = await apiClient.delete<ApiEnvelope<boolean>>(
      `/departments/${departmentId}`,
    );

    if (response.data.isError || response.data.result !== true) {
      throw new Error(
        response.data.errors?.[0]?.message ?? "Не удалось удалить департамент",
      );
    }
  },

  restoreDepartment: async (departmentId: string): Promise<void> => {
    const response = await apiClient.post<ApiEnvelope<boolean>>(
      `/departments/${departmentId}/restore`,
    );

    if (response.data.isError || response.data.result !== true) {
      throw new Error(
        response.data.errors?.[0]?.message ??
          "Не удалось восстановить департамент",
      );
    }
  },

  changeParent: async (
    departmentId: string,
    parent: ChangeDepartmentParentDto,
  ): Promise<ChangeDepartmentParentResponse> => {
    const response = await apiClient.put<
      ApiEnvelope<ChangeDepartmentParentResponse>
    >(`/departments/${departmentId}/parent`, parent);

    return getResult(response.data, "Не удалось изменить родительский департамент");
  },

  changeChiefPosition: async (
    departmentId: string,
    positionId: string,
  ): Promise<void> => {
    const response = await apiClient.put<ApiEnvelope<boolean>>(
      `/departments/${departmentId}/chief-position`,
      positionId,
    );

    if (response.data.isError || response.data.result !== true) {
      throw new Error(
        response.data.errors?.[0]?.message ??
          "Не удалось изменить должность руководителя",
      );
    }
  },

  linkLocation: async (
    departmentId: string,
    locationId: string,
  ): Promise<void> => {
    const response = await apiClient.patch<ApiEnvelope<unknown>>(
      `/departments/${departmentId}/locations/${locationId}`,
    );

    getResult(response.data, "Не удалось добавить офис департаменту");
  },

  detachLocation: async (
    departmentId: string,
    locationId: string,
  ): Promise<void> => {
    const response = await apiClient.delete<ApiEnvelope<boolean>>(
      `/departments/${departmentId}/locations/${locationId}`,
    );

    if (response.data.isError || response.data.result !== true) {
      throw new Error(
        response.data.errors?.[0]?.message ??
          "Не удалось удалить офис у департамента",
      );
    }
  },

  linkPosition: async (
    departmentId: string,
    positionId: string,
  ): Promise<void> => {
    const response = await apiClient.post<ApiEnvelope<unknown>>(
      `/departments/${departmentId}/positions/${positionId}`,
    );

    getResult(response.data, "Не удалось добавить должность департаменту");
  },

  detachPosition: async (
    departmentId: string,
    positionId: string,
  ): Promise<void> => {
    const response = await apiClient.delete<ApiEnvelope<boolean>>(
      `/departments/${departmentId}/positions/${positionId}`,
    );

    if (response.data.isError || response.data.result !== true) {
      throw new Error(
        response.data.errors?.[0]?.message ??
          "Не удалось удалить должность у департамента",
      );
    }
  },

  getById: async (departmentId: string): Promise<GetDepartmentResponse> => {
    const response = await apiClient.get<ApiEnvelope<GetDepartmentResponse>>(
      `/departments/${departmentId}`,
    );

    return getResult(response.data, "Не удалось загрузить департамент");
  },

  getTree: async (
    isDeleted = false,
  ): Promise<DepartmentTreeItemResponse[]> => {
    const query = isDeleted ? "?isDeleted=true" : "";
    const response =
      await apiClient.get<ApiEnvelope<DepartmentTreeItemResponse[]>>(
        `/departments/tree${query}`,
      );

    return getResult(response.data, "Не удалось загрузить департаменты");
  },

  getChildren: async (
    departmentId: string,
    includeDeleted = false,
  ): Promise<DepartmentTreeItemResponse[]> => {
    const query = includeDeleted ? "?includeDeleted=true" : "";
    const response = await apiClient.get<
      ApiEnvelope<DepartmentTreeItemResponse[]>
    >(`/departments/${departmentId}/children${query}`);

    return getResult(
      response.data,
      "Не удалось загрузить дочерние департаменты",
    );
  },

  getAncestors: async (
    departmentId: string,
  ): Promise<DepartmentAncestorResponse[]> => {
    const response = await apiClient.get<
      ApiEnvelope<DepartmentAncestorResponse[]>
    >(`/departments/${departmentId}/ancestors`);

    return getResult(
      response.data,
      "Не удалось загрузить родительские департаменты",
    );
  },

  searchTree: async (
    query: string,
    isDeleted = false,
  ): Promise<DepartmentTreeSearchItemResponse[]> => {
    const params = new URLSearchParams({ q: query });
    if (isDeleted) {
      params.set("isDeleted", "true");
    }
    const response = await apiClient.get<
      ApiEnvelope<DepartmentTreeSearchItemResponse[]>
    >(`/departments/tree/search?${params.toString()}`);

    return getResult(response.data, "Не удалось выполнить поиск департаментов");
  },
};
