export type StatisticEvent = {
  id: string;
  objectId: string;
  objectTypeName: string;
  userName: string;
  level: number;
  action: number;
  description: string;
  dateTime: string;
  parentId: string | null;
  parentTypeName: string | null;
};
