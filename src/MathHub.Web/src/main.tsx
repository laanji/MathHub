import React from "react";
import { createRoot } from "react-dom/client";
import { App } from "./App";
import "./styles.css";
import "./fonts.css";
import "./typography.css";
import "./course-experience.css";
import "./brand-theme.css";
import "./landing-story.css";
createRoot(document.getElementById("root")!).render(
  <React.StrictMode>
    <App />
  </React.StrictMode>,
);
