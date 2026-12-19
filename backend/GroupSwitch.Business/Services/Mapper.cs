using GroupSwitch.Business.Dtos;
using GroupSwitch.Data.Models;

namespace GroupSwitch.Business.Services
{
    // Transforme les classes EF en DTO.
    // Attention : il faut avoir fait les Include nécessaires avant, sinon les propriétés de navigation sont null
    public static class Mapper
    {
        public static AssignmentDTO ToDTO(Assignment a) =>
            new(a.Id, a.StudentId, a.GroupId, a.Group!.Name, a.Group.StudyBlockId, a.Group.StudyBlock!.Name);

        public static CategoryDTO ToDTO(VirtualCategory c) => new(c.Id, c.Name);

        public static StudentDTO ToDTO(Student s) =>
            new(s.Id, s.Matricule, s.FirstName, s.LastName, s.Email,
                s.Assignments.Select(a => ToDTO(a)).ToList(),
                s.Categories.Select(c => ToDTO(c)).ToList());

        public static GroupDTO ToDTO(Group g) =>
            new(g.Id, g.Name, g.ScheduleName, g.Capacity, g.Assignments.Count, g.StudyBlockId);

        public static StudyBlockDTO ToDTO(StudyBlock b) =>
            new(b.Id, b.Name, b.ScheduleName,
                b.ScheduleUpdatedAt is null ? null : DateTime.SpecifyKind(b.ScheduleUpdatedAt.Value, DateTimeKind.Utc),
                b.Groups.Select(g => ToDTO(g)).ToList());

        public static SessionDTO ToDTO(CourseSession s) =>
            new(s.Id, s.StudyBlock!.Name, s.Subject, s.GroupName, s.Teacher, s.Room, s.Start, s.End);

        public static ChangeRequestDTO ToDTO(ChangeRequest r) =>
            new(r.Id, r.StudentId, $"{r.Student!.FirstName} {r.Student.LastName}",
                r.CurrentGroup!.StudyBlockId, r.CurrentGroup.StudyBlock!.Name,
                r.CurrentGroupId, r.CurrentGroup.Name,
                r.RequestedGroupId, r.RequestedGroup!.Name,
                r.Reason, r.Status.ToString(),
                DateTime.SpecifyKind(r.CreatedAt, DateTimeKind.Utc)); // la DB ne retient pas que la date est en UTC

        public static UserDTO ToDTO(User u) => new(u.Id, u.Username, u.Role, u.StudentId);
    }
}
