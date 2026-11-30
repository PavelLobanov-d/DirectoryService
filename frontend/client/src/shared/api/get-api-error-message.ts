import axios from "axios";
import type { ApiEnvelope } from "@/shared/types";

function containsRussian(text: string): boolean {
  return /[А-Яа-яЁё]/.test(text);
}

export function getApiErrorMessage(
  error: unknown,
  fallbackMessage: string,
  conflictMessage = "Запись с такими данными уже существует.",
): string {
  if (axios.isAxiosError<ApiEnvelope<unknown>>(error)) {
    const serverMessages = error.response?.data?.errors
      ?.map((item) => item.message?.trim())
      .filter(
        (message): message is string =>
          typeof message === "string" &&
          message.length > 0 &&
          containsRussian(message),
      );

    if (serverMessages?.length) {
      return serverMessages.join(" ");
    }

    const status = error.response?.status;
    if (status === 409) {
      return conflictMessage;
    }
    if (status === 400 || status === 422) {
      return "Проверьте корректность введённых данных.";
    }
    if (!error.response) {
      return "Не удалось связаться с сервером. Проверьте подключение.";
    }
    if (status !== undefined && status >= 500) {
      return "На сервере произошла ошибка. Попробуйте позже.";
    }

    return fallbackMessage;
  }

  if (error instanceof Error && containsRussian(error.message)) {
    return error.message;
  }

  return fallbackMessage;
}
