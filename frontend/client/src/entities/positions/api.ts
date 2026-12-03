import { apiClient } from "@/shared/api/axios-instance";

import type { ApiEnvelope, PagedResult } from "@/shared/types";
import type {
  CreatePositionMatrixDto,
  ChangePositionMatrixParentDto,
  ChangePositionMatrixParentResponse,
  GetPositionMatrixResponse,
  UpdatePositionMatrixDto,
  GetPositionsMatrixRequest,
  PositionMatrixTreeSearchItemResponse,
} from "./types";

function getResult<T>(envelope: ApiEnvelope<T>, fallbackMessage: string): T {
  if (envelope.isError || envelope.result === null) {
    throw new Error(envelope.errors?.[0]?.message ?? fallbackMessage);
  }

  return envelope.result;
}

export const PositionsApi = {
  createPosition: async (position: CreatePositionMatrixDto): Promise<void> => {
    const response = await apiClient.post<ApiEnvelope<unknown>>(
      "/positions",
      position,
    );

    getResult(response.data, "Не удалось создать должность");
  },

  getAll: async (): Promise<GetPositionMatrixResponse[]> => {
    return PositionsApi.getAllPagged();
  },

  searchTree: async (
    query: string,
    isDeleted?: boolean | null,
  ): Promise<PositionMatrixTreeSearchItemResponse[]> => {
    const queryParams = new URLSearchParams({ q: query });
    if (isDeleted !== undefined && isDeleted !== null) {
      queryParams.set("isDeleted", String(isDeleted));
    }
    const response = await apiClient.get<
      ApiEnvelope<PositionMatrixTreeSearchItemResponse[]>
    >(`/positions/search?${queryParams.toString()}`);

    return getResult(response.data, "Не удалось выполнить поиск должностей");
  },

  getAllPagged: async (
    isDeleted?: boolean | null,
  ): Promise<GetPositionMatrixResponse[]> => {
    const pageSize = 100;
    const positions: GetPositionMatrixResponse[] = [];
    let page = 1;
    let totalCount = 0;

    do {
      const result = await PositionsApi.getPositions({
        sortBy: "name",
        sortDir: "asc",
        page,
        pageSize,
        isDeleted,
      });
      if (result.items.length === 0) {
        break;
      }
      positions.push(...result.items);
      totalCount = result.totalCount;
      page += 1;
    } while (positions.length < totalCount);

    return positions;
  },

  getPositions: async (
    params: GetPositionsMatrixRequest,
  ): Promise<PagedResult<GetPositionMatrixResponse>> => {
    const queryParams = new URLSearchParams();
    if (params.search) {
      queryParams.set("search", params.search);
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
    if (params.isDeleted !== undefined && params.isDeleted !== null) {
      queryParams.set("isDeleted", String(params.isDeleted));
    }

    const response = await apiClient.get<
      ApiEnvelope<PagedResult<GetPositionMatrixResponse>>
    >(`/positions?${queryParams.toString()}`);

    if (response.data.isError || response.data.result === null) {
      throw new Error(
        response.data.errors?.[0]?.message ?? "Не удалось получить должности",
      );
    }

    return response.data.result;
  },

  getById: async (id: string): Promise<GetPositionMatrixResponse> => {
    const response = await apiClient.get<
      ApiEnvelope<GetPositionMatrixResponse>
    >(`/positions/${id}`);

    return getResult(response.data, "Не удалось загрузить должность");
  },

  updatePosition: async (
    id: string,
    position: UpdatePositionMatrixDto,
  ): Promise<void> => {
    const response = await apiClient.put<ApiEnvelope<boolean>>(
      `/positions/${id}`,
      position,
    );

    if (response.data.isError || response.data.result !== true) {
      throw new Error(
        response.data.errors?.[0]?.message ?? "Не удалось изменить должность",
      );
    }
  },

  changeParent: async (
    id: string,
    parent: ChangePositionMatrixParentDto,
  ): Promise<ChangePositionMatrixParentResponse> => {
    const response = await apiClient.put<
      ApiEnvelope<ChangePositionMatrixParentResponse>
    >(`/positions/${id}/parent`, parent);

    return getResult(
      response.data,
      "Не удалось изменить родительскую должность",
    );
  },

  deletePosition: async (id: string): Promise<void> => {
    const response = await apiClient.delete<ApiEnvelope<boolean>>(
      `/positions/${id}`,
    );

    if (response.data.isError || response.data.result !== true) {
      throw new Error(
        response.data.errors?.[0]?.message ?? "Не удалось удалить должность",
      );
    }
  },

  restorePosition: async (id: string): Promise<void> => {
    const response = await apiClient.post<ApiEnvelope<boolean>>(
      `/positions/${id}/restore`,
    );

    if (response.data.isError || response.data.result !== true) {
      throw new Error(
        response.data.errors?.[0]?.message ?? "Не удалось восстановить должность",
      );
    }
  },

  getChildren: async (
    id: string,
    includeDeleted = false,
  ): Promise<GetPositionMatrixResponse[]> => {
    const queryParams = new URLSearchParams({
      includeDeleted: String(includeDeleted),
    });
    const response = await apiClient.get<
      ApiEnvelope<GetPositionMatrixResponse[]>
    >(`/positions/${id}/children?${queryParams.toString()}`);

    return getResult(response.data, "Не удалось загрузить дочерние должности");
  },
};
