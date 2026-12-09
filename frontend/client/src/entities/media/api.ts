import axios from "axios";
import type { ApiEnvelope } from "@/shared/types";

const fileServiceClient = axios.create({
  baseURL: "/file-service",
  headers: {
    "Content-Type": "application/json",
  },
});

// Directory Service пока не передаёт пользователя во фронтенд.
// Стабильный system uploader сохраняет требование File Service к автору загрузки.
const SYSTEM_UPLOADER_ID = "00000000-0000-0000-0000-000000000001";

type UploadTicket = {
  fileId: string;
  uploadUrl: string;
  method: string;
  headers: Record<string, string>;
};

function getResult<T>(envelope: ApiEnvelope<T>, fallbackMessage: string): T {
  if (envelope.isError || envelope.result === null) {
    throw new Error(envelope.errors?.[0]?.message ?? fallbackMessage);
  }

  return envelope.result;
}

function getUploadErrorMessage(error: unknown): string {
  if (axios.isAxiosError<ApiEnvelope<unknown>>(error)) {
    return (
      error.response?.data.errors?.[0]?.message ??
      "Не удалось загрузить изображение"
    );
  }
  return error instanceof Error
    ? error.message
    : "Не удалось загрузить изображение";
}

export const MediaFilesApi = {
  uploadOfficePhoto: async (file: File, locationId: string): Promise<string> => {
    const response = await fileServiceClient.post<ApiEnvelope<UploadTicket>>(
      "/api/files/upload",
      {
        fileName: file.name,
        contentType: file.type,
        sizeBytes: file.size,
        purpose: "OfficePhoto",
        uploadedBy: SYSTEM_UPLOADER_ID,
        targetEntityType: "Location",
        targetEntityId: locationId,
        isTemporary: false,
      },
    );
    const ticket = getResult(
      response.data,
      "Не удалось начать загрузку изображения",
    );

    try {
      const uploadResponse = await fetch(ticket.uploadUrl, {
        method: ticket.method,
        headers: ticket.headers,
        body: file,
      });

      if (!uploadResponse.ok) {
        throw new Error("Хранилище не приняло изображение.");
      }

      const completion = await fileServiceClient.post<ApiEnvelope<unknown>>(
        `/api/files/${ticket.fileId}/complete`,
      );
      getResult(
        completion.data,
        "Не удалось завершить загрузку изображения",
      );

      return ticket.fileId;
    } catch (error) {
      try {
        await MediaFilesApi.cancelUpload(ticket.fileId);
      } catch (cleanupError) {
        throw new Error(
          `${getUploadErrorMessage(error)} Не удалось отменить незавершённую загрузку: ${getUploadErrorMessage(cleanupError)}`,
        );
      }

      throw error;
    }
  },

  cancelUpload: async (fileId: string): Promise<void> => {
    const response = await fileServiceClient.post<ApiEnvelope<unknown>>(
      `/api/files/${fileId}/cancel`,
    );
    getResult(response.data, "Не удалось отменить загрузку изображения");
  },
};
