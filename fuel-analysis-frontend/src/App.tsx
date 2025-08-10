import React from 'react';
import { BrowserRouter as Router, Routes, Route, Link } from 'react-router-dom';
import { AppBar, Toolbar, Typography, Button, Container, Box, IconButton, Drawer, List, ListItemButton, ListItemIcon, ListItemText, Divider } from '@mui/material';
import dbhLogo from './assets/logo/dbhgroup_logo.jpeg';
import DashboardIcon from '@mui/icons-material/Dashboard';
import QueryStatsIcon from '@mui/icons-material/QueryStats';
import Dashboard from './components/Dashboard';
import MukerrerReport from './components/MukerrerReport';
import WebScraping from './components/WebScraping';
import LitreAnalysis from './components/LitreAnalysis';
import './App.css';

function App() {
  return (
    <Router>
      <div className="App">
        <AppBar
          position="static"
          elevation={0}
          sx={{
            background: 'linear-gradient(90deg, #0b1320 0%, #101b2e 100%)',
            color: '#e5e7eb',
            borderRadius: 10,
            border: '1px solid rgba(163,230,53,0.18)',
            backdropFilter: 'blur(6px)'
          }}
        >
          <Toolbar sx={{ display: 'flex', justifyContent: 'space-between', gap: 2 }}>
            <Box sx={{ display: 'flex', alignItems: 'center', width: '100%', justifyContent: 'center' }}>
              <Box component={Link} to="/" sx={{ display: 'flex', alignItems: 'center', gap: 1.5, textDecoration: 'none' }}>
                <img src={dbhLogo} alt="DBH Group" style={{ width: 28, height: 28, borderRadius: 6, objectFit: 'cover', boxShadow: '0 0 0 2px rgba(163,230,53,0.35)' }} />
                <Typography
                  variant="h6"
                  component="div"
                  sx={{ fontWeight: 800, letterSpacing: 0.6, color: '#e5e7eb' }}
                >
                  DBH Veri Analiz Sistemi
                </Typography>
              </Box>
            </Box>
          </Toolbar>
        </AppBar>

        {/* Sol sabit raporlar menüsü */}
        <Drawer variant="permanent" anchor="left"
          PaperProps={{ sx: { width: 240, background: '#0b1320', color: '#e5e7eb', borderRight: '1px solid rgba(163,230,53,0.18)', top: '64px', height: 'calc(100% - 64px)' } }}>
          <Box sx={{ p: 2, display: 'flex', alignItems: 'center', gap: 1.5 }}>
            <Typography sx={{ fontWeight: 800, color: '#a3e635' }}>Raporlar</Typography>
          </Box>
          <Divider sx={{ borderColor: 'rgba(163,230,53,0.18)' }} />
          <List>
            <ListItemButton component={Link} to="/web-scraping">
              <ListItemIcon sx={{ color: '#a3e635' }}><QueryStatsIcon /></ListItemIcon>
              <ListItemText primary="0-10L Analiz" />
            </ListItemButton>
            <ListItemButton component={Link} to="/mukerrer">
              <ListItemIcon sx={{ color: '#a3e635' }}><QueryStatsIcon /></ListItemIcon>
              <ListItemText primary="Mükerrer Raporu" />
            </ListItemButton>
            <ListItemButton component={Link} to="/litre-analiz">
              <ListItemIcon sx={{ color: '#a3e635' }}><QueryStatsIcon /></ListItemIcon>
              <ListItemText primary="Litre Analiz" />
            </ListItemButton>
          </List>
        </Drawer>

        <Container maxWidth="xl" sx={{ mt: 4 }}>
          <Routes>
            <Route path="/" element={<Dashboard />} />
            <Route path="/web-scraping" element={<WebScraping />} />
            <Route path="/mukerrer" element={<MukerrerReport />} />
            <Route path="/litre-analiz" element={<LitreAnalysis />} />
          </Routes>
        </Container>
      </div>
    </Router>
  );
}

export default App;
