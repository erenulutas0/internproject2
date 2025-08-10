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
  runTankStatusScrape: async (): Promise<{ success: boolean; message: string; fileName?: string }> => {
    const response = await api.post('/analysis/run-tank-status-scrape');
    return response.data;
  },
  getLatestTankStatusData: async (page: number = 1, pageSize: number = 50, fileName?: string): Promise<{
    success: boolean;
    data: any[];
    pagination: { currentPage: number; pageSize: number; totalCount: number; totalPages: number };
  }> => {
    const params = new URLSearchParams({ page: String(page), pageSize: String(pageSize) });
    if (fileName) params.append('fileName', fileName);
    const response = await api.get(`/analysis/latest-tank-status-data?${params.toString()}`);
    return response.data;
  },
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

  getLatestExcelData: async (page: number = 1, pageSize: number = 20, fileName?: string): Promise<{
    success: boolean;
    data: any[];
    pagination: {
      currentPage: number;
      pageSize: number;
      totalCount: number;
      totalPages: number;
    };
  }> => {
    const params = new URLSearchParams({ page: String(page), pageSize: String(pageSize) });
    if (fileName) params.append('fileName', fileName);
    const response = await api.get(`/analysis/latest-excel-data?${params.toString()}`);
    return response.data;
  },

  // Mükerrer raporu
  runMukerrerAnalysis: async (startDate: string, endDate: string): Promise<{
    success: boolean;
    message: string;
    fileName?: string;
    error?: string;
    startDate?: string;
    endDate?: string;
  }> => {
    const response = await api.post('/analysis/run-mukerrer-analysis', { startDate, endDate });
    return response.data;
  },

  // Litre aralığı analizi
  runLitreRangeAnalysis: async (startDate: string, endDate: string, min: number, max: number): Promise<{
    success: boolean;
    message: string;
    fileName?: string;
    error?: string;
  }> => {
    const response = await api.post('/analysis/run-litre-range-analysis', { startDate, endDate, minLitre: min, maxLitre: max });
    return response.data;
  },
  getLatestLitreRangeData: async (page: number = 1, pageSize: number = 20, fileName?: string): Promise<{
    success: boolean;
    data: any[];
    pagination: { currentPage: number; pageSize: number; totalCount: number; totalPages: number };
  }> => {
    const params = new URLSearchParams({ page: String(page), pageSize: String(pageSize) });
    if (fileName) params.append('fileName', fileName);
    const response = await api.get(`/analysis/latest-litre-range-data?${params.toString()}`);
    return response.data;
  },

  // Analiz geçmişi (son 5)
  listRecentFiles: async (pattern: string): Promise<{ success: boolean; files: Array<{ fileName: string; lastModified: string }> }> => {
    // Reuse latest endpoints by reading directory via a small backend extension would be best,
    // but as a simple approach we ask latest data first; backend already picks newest. Here kept for future.
    const response = await api.get(`/analysis/list-recent?pattern=${encodeURIComponent(pattern)}`);
    return response.data;
  },
  runCombinedAnalysis: async (startDate: string, endDate: string): Promise<{
    success: boolean;
    message: string;
    fileName?: string;
    error?: string;
  }> => {
    const response = await api.post('/analysis/run-combined-analysis', { startDate, endDate });
    return response.data;
  },

  getLatestMukerrerData: async (page: number = 1, pageSize: number = 20, fileName?: string): Promise<{
    success: boolean;
    data: any[];
    pagination: { currentPage: number; pageSize: number; totalCount: number; totalPages: number };
  }> => {
    const params = new URLSearchParams({ page: String(page), pageSize: String(pageSize) });
    if (fileName) params.append('fileName', fileName);
    const response = await api.get(`/analysis/latest-mukerrer-data?${params.toString()}`);
    return response.data;
  },

  // Web scraping için yeni metodlar
  runWebScraping: async (startDate: string, endDate: string): Promise<{
    success: boolean;
    message: string;
    data?: string;
    error?: string;
  }> => {
    // API'ye tarih-only string gönderiyoruz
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

  run010LAnalysis: async (startDate: string, endDate: string): Promise<{
    success: boolean;
    message: string;
    fileName?: string;
    error?: string;
    startDate?: string;
    endDate?: string;
  }> => {
    const response = await api.post('/analysis/run-010l-analysis', { startDate, endDate });
    return response.data;
  },

  download010L: async (fileName: string): Promise<Blob> => {
    const response = await api.get(`/analysis/download-010l/${fileName}`, { responseType: 'blob' });
    return response.data;
  },
  // convenience: default download name
  download010LDefault: async (): Promise<Blob> => {
    const response = await api.get('/analysis/download-010l/0-10L%20analiz.xlsx', { responseType: 'blob' });
    return response.data;
  }
};

export { api }; 