# FixFlow — Phase 10: Real-User Testing & Feedback Plan

Per Semester Project Guideline §9, test the deployed application (Web PWA + MAUI Mobile App) with **at least 5 real users** (classmates, faculty, or campus staff) before the final viva on **December 18, 2026**.

---

## 1. User Testing Protocol

1. **Setup:** Provide testers with the public Blazor PWA URL and/or installed MAUI app (Windows/Android).
2. **Tasks Given to Each Tester:**
   - Register a new Requester account (or sign in).
   - Submit a realistic campus service request (title, category, priority, description).
   - Track the request status and inspect update remarks.
   - Ask the FixFlow AI Assistant one question about request procedures.
   - (Mobile testers) Disconnect Wi-Fi/network, reopen the app, verify cached requests load from SQLite, submit an offline request, reconnect, and tap **Sync**.
3. **Evaluation Criteria (1–5 Scale):**
   - Ease of registration & login
   - Request submission clarity
   - Dashboard & table usability
   - Request tracking & real-time updates
   - Overall experience

---

## 2. Feedback Collection Sheet (Template for Viva Evidence)

| Tester # | Role / Background | Registration (1-5) | Submission (1-5) | Dashboard (1-5) | Tracking (1-5) | Overall (1-5) | Comments / Issues Found |
|---|---|---|---|---|---|---|---|
| 1 | Classmate | _Pending_ | _Pending_ | _Pending_ | _Pending_ | _Pending_ | |
| 2 | Classmate | _Pending_ | _Pending_ | _Pending_ | _Pending_ | _Pending_ | |
| 3 | Lab Assistant | _Pending_ | _Pending_ | _Pending_ | _Pending_ | _Pending_ | |
| 4 | Student | _Pending_ | _Pending_ | _Pending_ | _Pending_ | _Pending_ | |
| 5 | Faculty / Peer | _Pending_ | _Pending_ | _Pending_ | _Pending_ | _Pending_ | |

---

## 3. Bugs Discovered & Fixes Log

| Bug ID | Reported By | Description | Fix Applied | Verified |
|---|---|---|---|---|
| BUG-01 | Automated Integration Test | Assigning a ticket picked the first alphabetical technician while test acted as IT tech | Updated test & UI selector to clearly show technician specialization/name | Yes |
| _BUG-02_ | _User Testing_ | _Record user-discovered issues here during Dec 15–17 testing_ | | |
