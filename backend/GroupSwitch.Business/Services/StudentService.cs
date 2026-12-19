using GroupSwitch.Business.Dtos;
using GroupSwitch.Business.Interfaces;
using GroupSwitch.Data.DataAccess;
using GroupSwitch.Data.Models;
using Microsoft.EntityFrameworkCore;

namespace GroupSwitch.Business.Services
{
    public class StudentService : IStudentService
    {
        private readonly GroupSwitchContext context;

        // DI : le contexte est injecté par le constructeur
        public StudentService(GroupSwitchContext _context)
        {
            context = _context;
        }

        public async Task<List<StudentDTO>> List()
        {
            // lecture seule => pas besoin du ChangeTracker
            var students = await StudentsWithDetails()
                .AsNoTracking()
                .OrderBy(s => s.LastName)
                .ThenBy(s => s.FirstName)
                .ToListAsync();

            return students.Select(s => Mapper.ToDTO(s)).ToList();
        }

        public async Task<StudentDTO?> Get(int id)
        {
            var student = await StudentsWithDetails().FirstOrDefaultAsync(s => s.Id == id);

            if (student is null) return null;

            return Mapper.ToDTO(student);
        }

        public async Task<StudentDTO> Create(StudentInputDTO newStudent)
        {
            Validate(newStudent);

            if (await context.Students.AnyAsync(s => s.Matricule == newStudent.Matricule))
                throw new ArgumentException("Un étudiant avec ce matricule existe déjà");

            var student = new Student
            {
                Matricule = newStudent.Matricule,
                FirstName = newStudent.FirstName,
                LastName = newStudent.LastName,
                Email = newStudent.Email
            };

            context.Students.Add(student); // ne rajoute pas directement dans la DB !!
            await context.SaveChangesAsync();

            return Mapper.ToDTO(student);
        }

        public async Task<StudentDTO?> Update(int id, StudentInputDTO newStudent)
        {
            Validate(newStudent);

            var oldStudent = await StudentsWithDetails().FirstOrDefaultAsync(s => s.Id == id);

            if (oldStudent is null) return null;

            if (await context.Students.AnyAsync(s => s.Matricule == newStudent.Matricule && s.Id != id))
                throw new ArgumentException("Un autre étudiant a déjà ce matricule");

            // on ne touche qu'aux infos de l'étudiant, pas à ses affectations
            oldStudent.Matricule = newStudent.Matricule;
            oldStudent.FirstName = newStudent.FirstName;
            oldStudent.LastName = newStudent.LastName;
            oldStudent.Email = newStudent.Email;

            await context.SaveChangesAsync();

            return Mapper.ToDTO(oldStudent);
        }

        public async Task<bool> Delete(int id)
        {
            var oldStudent = await context.Students.FirstOrDefaultAsync(s => s.Id == id);

            if (oldStudent is null) return false;

            // on supprime aussi le compte de connexion lié à cet étudiant
            var users = await context.Users.Where(u => u.StudentId == id).ToListAsync();
            context.Users.RemoveRange(users);

            // ses affectations et ses demandes sont supprimées en cascade par la DB
            context.Students.Remove(oldStudent);
            await context.SaveChangesAsync();

            return true;
        }

        public async Task<StudentDTO?> SetCategories(int id, List<int> categoryIds)
        {
            var student = await StudentsWithDetails().FirstOrDefaultAsync(s => s.Id == id);

            if (student is null) return null;

            var categories = await context.VirtualCategories
                .Where(c => categoryIds.Contains(c.Id))
                .ToListAsync();

            if (categories.Count != categoryIds.Distinct().Count())
                throw new ArgumentException("Une des catégories n'existe pas");

            // EF met à jour la table intermédiaire tout seul
            student.Categories = categories;
            await context.SaveChangesAsync();

            return Mapper.ToDTO(student);
        }

        // un étudiant avec ses affectations (groupe + bloc) et ses catégories
        private IQueryable<Student> StudentsWithDetails()
        {
            return context.Students
                .Include(s => s.Assignments)
                    .ThenInclude(a => a.Group)
                        .ThenInclude(g => g!.StudyBlock)
                .Include(s => s.Categories);
        }

        private void Validate(StudentInputDTO student)
        {
            if (string.IsNullOrWhiteSpace(student.Matricule))
                throw new ArgumentException("Le matricule est obligatoire");

            if (string.IsNullOrWhiteSpace(student.FirstName) || string.IsNullOrWhiteSpace(student.LastName))
                throw new ArgumentException("Le nom et le prénom sont obligatoires");
        }
    }
}
