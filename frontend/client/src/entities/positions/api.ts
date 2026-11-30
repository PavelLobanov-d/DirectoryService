import { apiClient } from "@/shared/api/axios-instance";

import type { ApiEnvelope } from "@/shared/types";
import type { GetPositionMatrixResponse } from "./types";

function getResult<T>(envelope: ApiEnvelope<T>, fallbackMessage: string): T {
  if (envelope.isError || envelope.result === null) {
    throw new Error(envelope.errors?.[0]?.message ?? fallbackMessage);
  }

  return envelope.result;
}

export const PositionsApi = {
  getAll: async (): Promise<GetPositionMatrixResponse[]> => {
    const response =
      await apiClient.get<ApiEnvelope<GetPositionMatrixResponse[]>>(
        "/positions",
      );

    return getResult(response.data, "Не удалось загрузить должности");
  },

  getById: async (id: string): Promise<GetPositionMatrixResponse> => {
    const response = await apiClient.get<
      ApiEnvelope<GetPositionMatrixResponse>
    >(`/positions/${id}`);

    return getResult(response.data, "Не удалось загрузить должность");
  },

  getChildren: async (id: string): Promise<GetPositionMatrixResponse[]> => {
    const response = await apiClient.get<
      ApiEnvelope<GetPositionMatrixResponse[]>
    >(`/positions/${id}/children`);

    return getResult(response.data, "Не удалось загрузить дочерние должности");
  },
};
