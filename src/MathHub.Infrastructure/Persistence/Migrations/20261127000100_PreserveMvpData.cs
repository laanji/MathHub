using MathHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
namespace MathHub.Infrastructure.Persistence.Migrations;
[DbContext(typeof(MathHubDbContext))]
[Migration("20261127000100_PreserveMvpData")]
public sealed class PreserveMvpData : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Grandfather existing MVP accounts only. New accounts have a verification/invitation token.
        migrationBuilder.Sql("UPDATE identity.users u SET email_confirmed=true WHERE NOT EXISTS(SELECT 1 FROM identity.account_tokens t WHERE t.user_id=u.id)");
        migrationBuilder.Sql("UPDATE learning.teachers SET active=true, verified=true WHERE user_id IS NULL AND id IN ('813b10fe-8415-4cdf-bf56-94340d06b101','813b10fe-8415-4cdf-bf56-94340d06b102')");
        migrationBuilder.Sql("UPDATE assessment.tests SET question_started_at=started_at WHERE question_started_at < '2000-01-01'");
        // A successful MVP reservation already paid the first lesson. Preserve that credit once.
        migrationBuilder.Sql(@"WITH added AS (
            INSERT INTO billing.ledger(id, student_id, actor_id, request_id, kind, amount, description, created_at)
            SELECT p.id,p.student_id,p.student_id,p.request_id,'EnrollmentCredit',p.amount,'Передплата першого заняття з MVP',p.created_at
            FROM billing.payments p WHERE p.status='Succeeded'
              AND NOT EXISTS(SELECT 1 FROM billing.ledger l WHERE l.student_id=p.student_id AND l.request_id=p.request_id)
            RETURNING student_id,amount
        ) UPDATE identity.users u SET balance=u.balance+c.total FROM (SELECT student_id,SUM(amount) AS total FROM added GROUP BY student_id)c WHERE u.id=c.student_id");
    }
    protected override void Down(MigrationBuilder migrationBuilder) { }
}
