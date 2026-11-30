export type PagedResult<T> = {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
};

export type ApiEnvelope<T> = {
  result: T | null;
  errors: Array<{
    code: string | null;
    message: string | null;
  }> | null;
  isError: boolean;
};
