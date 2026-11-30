import axios from "axios";

export const apiClient = axios.create({
  baseURL: "http://localhost:5155",
  headers: {
    "Content-Type": "application/json",
  },
});
