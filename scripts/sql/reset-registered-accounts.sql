BEGIN;
SET LOCAL lock_timeout = '10s';
SET LOCAL statement_timeout = '45s';
-- Explicit tables and restrictive FKs: a new dependency causes rollback, never CASCADE.
LOCK TABLE identity.users, identity.parent_links, identity.auth_sessions,
 identity.refresh_tokens, identity.account_tokens, assessment.tests,
 assessment.test_answers, groups.enrollments, billing.payments,
 billing.demo_checkouts, billing.ledger, learning.teachers, learning.attendance,
 learning.submissions, learning.uploads, notifications.notices, notifications.mail_outbox,
 gamification.activities, gamification.daily_answers, support.tickets,
 support.messages, platform.request_receipts, platform.audit, assessment.certificates, learning.module_participants, learning.reviews, learning.teacher_documents, gamification.league_profiles IN EXCLUSIVE MODE;
CREATE TEMP TABLE reset_users ON COMMIT DROP AS
 SELECT id, email FROM identity.users WHERE lower(email) <> lower(:'admin_email')
 AND (:'email_filter' = '' OR lower(email) = lower(:'email_filter'));
CREATE TEMP TABLE reset_tests ON COMMIT DROP AS SELECT id FROM assessment.tests WHERE student_id IN (SELECT id FROM reset_users);
CREATE TEMP TABLE reset_enrollments ON COMMIT DROP AS SELECT id FROM groups.enrollments WHERE student_id IN (SELECT id FROM reset_users);
CREATE TEMP TABLE reset_tickets ON COMMIT DROP AS SELECT id FROM support.tickets WHERE user_id IN (SELECT id FROM reset_users);
DELETE FROM support.messages WHERE author_id IN (SELECT id FROM reset_users) OR ticket_id IN (SELECT id FROM reset_tickets);
DELETE FROM support.tickets WHERE id IN (SELECT id FROM reset_tickets);
DELETE FROM identity.parent_links WHERE child_id IN (SELECT id FROM reset_users) OR parent_id IN (SELECT id FROM reset_users);
DELETE FROM identity.account_tokens WHERE user_id IN (SELECT id FROM reset_users);
DELETE FROM identity.refresh_tokens WHERE session_id IN (SELECT id FROM identity.auth_sessions WHERE user_id IN (SELECT id FROM reset_users));
DELETE FROM identity.auth_sessions WHERE user_id IN (SELECT id FROM reset_users);
DELETE FROM assessment.certificates WHERE student_id IN (SELECT id FROM reset_users);
DELETE FROM learning.module_participants WHERE student_id IN (SELECT id FROM reset_users);
DELETE FROM learning.reviews WHERE student_id IN (SELECT id FROM reset_users) OR author_id IN (SELECT id FROM reset_users);
DELETE FROM gamification.league_profiles WHERE student_id IN (SELECT id FROM reset_users);
UPDATE gamification.league_profiles SET opt_in=false, parent_consent=false WHERE changed_by IN (SELECT id FROM reset_users);
DELETE FROM learning.teacher_documents WHERE upload_id IN (SELECT id FROM learning.uploads WHERE owner_id IN (SELECT id FROM reset_users));
DELETE FROM assessment.test_answers WHERE test_id IN (SELECT id FROM reset_tests);
DELETE FROM assessment.tests WHERE id IN (SELECT id FROM reset_tests);
DELETE FROM billing.payments WHERE enrollment_id IN (SELECT id FROM reset_enrollments) OR student_id IN (SELECT id FROM reset_users);
DELETE FROM groups.enrollments WHERE id IN (SELECT id FROM reset_enrollments);
DELETE FROM billing.demo_checkouts WHERE user_id IN (SELECT id FROM reset_users);
DELETE FROM billing.ledger WHERE student_id IN (SELECT id FROM reset_users) OR actor_id IN (SELECT id FROM reset_users);
DELETE FROM learning.attendance WHERE student_id IN (SELECT id FROM reset_users);
DELETE FROM learning.submissions WHERE student_id IN (SELECT id FROM reset_users) OR file_id IN (SELECT id FROM learning.uploads WHERE owner_id IN (SELECT id FROM reset_users));
DELETE FROM learning.uploads WHERE owner_id IN (SELECT id FROM reset_users);
DELETE FROM notifications.mail_outbox WHERE user_id IN (SELECT id FROM reset_users) OR lower(recipient) IN (SELECT lower(email) FROM reset_users);
DELETE FROM notifications.notices WHERE user_id IN (SELECT id FROM reset_users);
DELETE FROM gamification.activities WHERE student_id IN (SELECT id FROM reset_users);
DELETE FROM gamification.daily_answers WHERE student_id IN (SELECT id FROM reset_users);
DELETE FROM platform.request_receipts WHERE student_id IN (SELECT id FROM reset_users);
DELETE FROM platform.audit WHERE actor_id IN (SELECT id FROM reset_users) OR target_id IN (SELECT id FROM reset_users);
UPDATE learning.teachers SET user_id = NULL WHERE user_id IN (SELECT id FROM reset_users);
DELETE FROM identity.users WHERE id IN (SELECT id FROM reset_users);
SELECT count(*) FROM reset_users;
COMMIT;
