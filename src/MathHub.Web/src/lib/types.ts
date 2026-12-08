export interface Account {
  id: string;
  email: string;
  displayName: string;
  role: "Student" | "Parent" | "Teacher" | "Support" | "Administrator";
  birthDate: string;
  mathScore: number | null;
  lastTestAt: string | null;
  rank: string | null;
  subRank: string | null;
}
export interface Context {
  id: string;
  name: string;
  initialTheta: number;
  topics: string[];
}
export interface Test {
  kind: "Entry" | "LevelUp" | "Exit";
  id: string;
  context: string;
  status: string;
  version: number;
  minimumQuestions: number;
  maximumQuestions: number;
  question: {
    id: string;
    text: string;
    topic: string;
    answerType: "SingleChoice" | "Numeric";
    options: string[];
    startedAt: string;
  } | null;
  result: {
    mathScore: number;
    rank: string;
    subRank: string;
    correct: number;
    total: number;
    completedAt: string;
    baselineScore: number | null;
    gain: number | null;
  } | null;
}
export interface Course {
  teacherId: string | null;
  format: "Group" | "Individual";
  studyMode: "Online" | "Offline";
  weeklyLessons: number;
  purpose: string;
  minAge: number;
  maxAge: number;
  comparisonPrice: number | null;
  location: string;
  id: string;
  title: string;
  description: string;
  context: string;
  pricePerLesson: number;
  slots: string[];
}
export interface Enrollment {
  format: "Group" | "Individual";
  id: string;
  courseId: string;
  courseTitle: string;
  groupId: string;
  slot: string;
  status: string;
  groupState: string;
  deltaLimit: number;
  activeCount: number;
  occupiedSeats: number;
  scoreAtEntry: number;
  priceSnapshot: number;
  reservedUntil: string;
}
export interface Child {
  id: string;
  displayName: string;
  confirmed: boolean;
  mathScore: number | null;
}
export interface Question {
  id: string;
  context: string;
  text: string;
  topic: string;
  rank: string;
  answerType: "SingleChoice" | "Numeric";
  numericTolerance: number;
  optionsJson: string;
  correctAnswer: string;
  explanation: string;
  difficulty: number;
  version: number;
  active: boolean;
}
