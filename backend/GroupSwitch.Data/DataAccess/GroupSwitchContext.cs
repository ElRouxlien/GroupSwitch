using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Data.DataAccess
{
    // Le DbContext fait le lien entre nos classes et la DB
    // Pas besoin de ContextFactory ici : avec ASP.NET c'est la DI qui fournit le contexte (AddDbContext dans Program.cs)
    public class GroupSwitchContext : DbContext
    {
        public GroupSwitchContext(DbContextOptions<GroupSwitchContext> options)
            : base(options)
        { }

        // les tables qu'EF va créer et manipuler
        public DbSet<Student> Students { get; set; }
        public DbSet<StudyBlock> StudyBlocks { get; set; }
        public DbSet<Group> Groups { get; set; }
        public DbSet<Assignment> Assignments { get; set; }
        public DbSet<VirtualCategory> VirtualCategories { get; set; }
        public DbSet<ChangeRequest> ChangeRequests { get; set; }
        public DbSet<CourseSession> CourseSessions { get; set; }
        public DbSet<User> Users { get; set; }

        // configuration du modèle au moment de sa création (API Fluent)
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // pas 2 étudiants avec le même matricule
            modelBuilder.Entity<Student>().HasIndex(s => s.Matricule).IsUnique();

            // pas 2 comptes avec le même nom d'utilisateur
            modelBuilder.Entity<User>().HasIndex(u => u.Username).IsUnique();

            // un étudiant ne peut pas être 2 fois dans le même groupe
            modelBuilder.Entity<Assignment>().HasIndex(a => new { a.StudentId, a.GroupId }).IsUnique();
        }
    }
}
