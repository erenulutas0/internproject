import React, { useState, useEffect } from 'react';
import { BarChart, Bar, XAxis, YAxis, CartesianGrid, Tooltip, ResponsiveContainer, PieChart, Pie, Cell } from 'recharts';
import { analysisService } from '../services/api';
import type { AnalysisSummary } from '../types';

const Dashboard: React.FC = () => {
  const [summary, setSummary] = useState<AnalysisSummary | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    const fetchSummary = async () => {
      try {
        const data = await analysisService.getSummary();
        setSummary(data);
      } catch (err) {
        setError('Veriler yüklenirken hata oluştu');
      } finally {
        setLoading(false);
      }
    };

    fetchSummary();
  }, []);

  if (loading) {
    return (
      <div className="loading">
        <div className="spinner"></div>
      </div>
    );
  }

  if (error) {
    return <div className="error-message">{error}</div>;
  }

  if (!summary) {
    return <div className="error-message">Veri bulunamadı</div>;
  }

  const COLORS = ['#0088FE', '#00C49F', '#FFBB28', '#FF8042', '#8884D8'];

  return (
    <div className="main-content">
      <div className="content-header">
        <h1 className="content-title">Dashboard</h1>
        <p className="content-subtitle">0-10L Yakıt Dolum Analizi Özeti</p>
      </div>

      <div className="stats-grid">
        <div className="stat-card">
          <div className="stat-title">Toplam Kayıt</div>
          <div className="stat-value">{summary.toplamKayit.toLocaleString()}</div>
          <div className="stat-change">Tüm veriler</div>
        </div>
        
        <div className="stat-card">
          <div className="stat-title">Geçerli Kayıt</div>
          <div className="stat-value">{summary.gecerliKayit.toLocaleString()}</div>
          <div className="stat-change">Analiz edilen</div>
        </div>
        
        <div className="stat-card">
          <div className="stat-title">0-10L Dolum</div>
          <div className="stat-value">{summary.toplam010LDoldurum.toLocaleString()}</div>
          <div className="stat-change">Şüpheli dolumlar</div>
        </div>
        
        <div className="stat-card">
          <div className="stat-title">Toplam Yakıt</div>
          <div className="stat-value">{summary.toplamYakitMiktari.toFixed(1)}L</div>
          <div className="stat-change">Toplam miktar</div>
        </div>
        
        <div className="stat-card">
          <div className="stat-title">Ortalama Dolum</div>
          <div className="stat-value">{summary.ortalamaDoldurum.toFixed(1)}L</div>
          <div className="stat-change">Ortalama</div>
        </div>
        
        <div className="stat-card">
          <div className="stat-title">Araç Sayısı</div>
          <div className="stat-value">{summary.islemYapilanAracSayisi}</div>
          <div className="stat-change">Toplam araç</div>
        </div>
      </div>

      <div className="chart-container">
        <h3 className="chart-title">Litre Aralığı Dağılımı</h3>
        <ResponsiveContainer width="100%" height={300}>
          <BarChart data={summary.litreAraliklari}>
            <CartesianGrid strokeDasharray="3 3" />
            <XAxis dataKey="aralik" />
            <YAxis />
            <Tooltip />
            <Bar dataKey="doldurumSayisi" fill="#667eea" />
          </BarChart>
        </ResponsiveContainer>
      </div>

      <div className="chart-container">
        <h3 className="chart-title">Litre Aralığı Yüzdesi</h3>
        <ResponsiveContainer width="100%" height={300}>
          <PieChart>
            <Pie
              data={summary.litreAraliklari}
              cx="50%"
              cy="50%"
              labelLine={false}
              label={({ aralik, yuzde }) => `${aralik}: %${yuzde.toFixed(1)}`}
              outerRadius={80}
              fill="#8884d8"
              dataKey="doldurumSayisi"
            >
              {summary.litreAraliklari.map((entry, index) => (
                <Cell key={`cell-${index}`} fill={COLORS[index % COLORS.length]} />
              ))}
            </Pie>
            <Tooltip />
          </PieChart>
        </ResponsiveContainer>
      </div>
    </div>
  );
};

export default Dashboard; 