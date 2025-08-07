import axios from 'axios';
import type { LoginRequest, RegisterRequest, AuthResponse, AnalysisSummary, AnalysisData, SupheliArac, IstasyonAnalizi } from '../types/index.js';

const API_BASE_URL = 'http://localhost:5000/api';

const api = axios.create({
  baseURL: API_BASE_URL,
  headers: {
    'Content-Type': 'application/json',
  },
});

// Request interceptor to add auth token
api.interceptors.request.use(
  (config) => {
    const token = localStorage.getItem('token');
    if (token) {
      config.headers.Authorization = `Bearer ${token}`;
    }
    return config;
  },
  (error) => {
    return Promise.reject(error);
  }
);

// Response interceptor to handle auth errors
api.interceptors.response.use(
  (response) => response,
  (error) => {
    if (error.response?.status === 401) {
      localStorage.removeItem('token');
      localStorage.removeItem('user');
      window.location.href = '/login';
    }
    return Promise.reject(error);
  }
);

export const authService = {
  login: async (credentials: LoginRequest): Promise<AuthResponse> => {
    const response = await api.post<AuthResponse>('/auth/login', credentials);
    return response.data;
  },

  register: async (userData: RegisterRequest): Promise<AuthResponse> => {
    const response = await api.post<AuthResponse>('/auth/register', userData);
    return response.data;
  },

  logout: () => {
    localStorage.removeItem('token');
    localStorage.removeItem('user');
  },
};

export const analysisService = {
  getSummary: async (): Promise<AnalysisSummary> => {
    const response = await api.get<AnalysisSummary>('/analysis/summary');
    return response.data;
  },

  getData: async (): Promise<AnalysisData[]> => {
    const response = await api.get<AnalysisData[]>('/analysis/data');
    return response.data;
  },

  getSuspiciousVehicles: async (): Promise<SupheliArac[]> => {
    const response = await api.get<SupheliArac[]>('/analysis/suspicious-vehicles');
    return response.data;
  },

  getStationAnalysis: async (): Promise<IstasyonAnalizi[]> => {
    const response = await api.get<IstasyonAnalizi[]>('/analysis/station-analysis');
    return response.data;
  },

  // Python analizi için yeni metodlar
  runPythonAnalysis: async (): Promise<{ success: boolean; message: string; output: string; error: string; excelGenerated: boolean }> => {
    const response = await api.post('/analysis/run-python-analysis');
    return response.data;
  },

  getPythonAnalysisStatus: async (): Promise<{ isRunning: boolean; lastAnalysisTime: string | null; excelExists: boolean; excelPath: string; excelLastModified: string | null }> => {
    const response = await api.get('/analysis/python-analysis-status');
    return response.data;
  },

  getLatestExcelData: async (page: number = 1, pageSize: number = 20): Promise<{
    success: boolean;
    data: any[];
    pagination: {
      currentPage: number;
      pageSize: number;
      totalCount: number;
      totalPages: number;
    };
  }> => {
    const response = await api.get(`/analysis/latest-excel-data?page=${page}&pageSize=${pageSize}`);
    return response.data;
  },

  // Web scraping için yeni metodlar
  runWebScraping: async (startDate: string, endDate: string): Promise<{
    success: boolean;
    message: string;
    data?: string;
    error?: string;
  }> => {
    const response = await api.post('/analysis/run-web-scraping', {
      startDate,
      endDate
    });
    return response.data;
  },

  getWebScrapingStatus: async (): Promise<{
    isRunning: boolean;
    lastScrapingTime: string | null;
    lastScrapedFile: string | null;
    error: string | null;
  }> => {
    const response = await api.get('/analysis/web-scraping-status');
    return response.data;
  },

  downloadScrapedFile: async (fileName: string): Promise<Blob> => {
    const response = await api.get(`/analysis/download-scraped-file/${fileName}`, {
      responseType: 'blob'
    });
    return response.data;
  },

  getScrapedFileContent: async (fileName: string): Promise<{
    success: boolean;
    fileName: string;
    fileSize: number;
    lastModified: string;
    content: string;
    contentType: string;
  }> => {
    const response = await api.get(`/analysis/scraped-file-content/${fileName}`);
    return response.data;
  },
};

export { api }; 