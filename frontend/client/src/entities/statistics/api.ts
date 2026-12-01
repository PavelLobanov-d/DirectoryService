import { apiClient } from "@/shared/api/axios-instance";
import type { ApiEnvelope } from "@/shared/types";
import type { StatisticEvent } from "./types";

function getResult<T>(envelope: ApiEnvelope<T>, fallbackMessage: string): T {
  if (envelope.isError || envelope.result === null) {
    throw new Error(envelope.errors?.[0]?.message ?? fallbackMessage);
  }

  return envelope.result;
}

export const StatisticsApi = {
  getByObjectId: async (objectId: string): Promise<StatisticEvent[]> => {
    const response = await apiClient.get<ApiEnvelope<StatisticEvent[]>>(
      `/statistics/by-object/${objectId}`,
    );

    return getResult(response.data, "Не удалось загрузить статистику объекта");
  },

  getByParentId: async (parentId: string): Promise<StatisticEvent[]> => {
    const response = await apiClient.get<ApiEnvelope<StatisticEvent[]>>(
      `/statistics/by-parent/${parentId}`,
    );

    return getResult(
      response.data,
      "Не удалось загрузить связанные события",
    );
  },
};
