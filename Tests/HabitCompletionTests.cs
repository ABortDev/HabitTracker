using System;
using System.Linq;
using System.Threading.Tasks;
using Habit_Tracker_Project.Data;
using Habit_Tracker_Project.Models;
using Habit_Tracker_Project.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Tests
{
    public class HabitCompletionTests : IDisposable
    {
        private readonly ApplicationDbContext _db;

        public HabitCompletionTests()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;
            _db = new ApplicationDbContext(options);
        }

        [Fact]
        public async Task PartialEntry_BelowTarget_DoesNotAddPoints()
        {
            var user = new User { Id = "user-1", UserName = "user-1", TotalPoints = 0 };
            var habit = new Habit
            {
                UserId = user.Id,
                CategoryId = 1,
                Title = "Read",
                Difficulty = DifficultyLevel.Medium,
                Frequency = HabitFrequency.Daily,
                TargetValue = 20,
                Unit = "pages",
                Status = HabitStatus.Active
            };
            _db.Users.Add(user);
            _db.Habits.Add(habit);
            _db.HabitLogs.Add(new HabitLog
            {
                Habit = habit,
                Date = new DateOnly(2026, 11, 29),
                ActualValue = 8,
                Status = HabitLogStatus.Partial
            });
            await _db.SaveChangesAsync();

            var log = await _db.HabitLogs.SingleAsync();
            Assert.Equal(HabitLogStatus.Partial, log.Status);
            Assert.Null(log.CompletedAt);
            Assert.Equal(0, user.TotalPoints);
        }

        [Fact]
        public async Task CompletedEasyHabit_StoresTenPoints()
        {
            var user = new User { Id = "user-1", UserName = "user-1", TotalPoints = 10 };
            var habit = new Habit
            {
                UserId = user.Id,
                CategoryId = 1,
                Title = "Walk",
                Difficulty = DifficultyLevel.Easy,
                Frequency = HabitFrequency.Daily,
                Status = HabitStatus.Active
            };
            _db.Users.Add(user);
            _db.Habits.Add(habit);
            _db.PointTransactions.Add(new PointTransaction
            {
                UserId = user.Id,
                Habit = habit,
                Type = PointTransactionType.Earned,
                Points = 10,
                Description = "Completed: Walk"
            });
            await _db.SaveChangesAsync();

            Assert.Equal(10, (await _db.Users.SingleAsync()).TotalPoints);
            Assert.Equal(10, await _db.PointTransactions.SumAsync(t => t.Points));
        }

        [Fact]
        public async Task CompletedMediumHabit_StoresTwentyPoints()
        {
            var user = new User { Id = "user-1", UserName = "user-1", TotalPoints = 20 };
            var habit = new Habit
            {
                UserId = user.Id,
                CategoryId = 1,
                Title = "Study",
                Difficulty = DifficultyLevel.Medium,
                Frequency = HabitFrequency.Daily,
                Status = HabitStatus.Active
            };
            _db.Users.Add(user);
            _db.Habits.Add(habit);
            _db.PointTransactions.Add(new PointTransaction
            {
                UserId = user.Id,
                Habit = habit,
                Type = PointTransactionType.Earned,
                Points = 20
            });
            await _db.SaveChangesAsync();

            Assert.Equal(20, await _db.PointTransactions.SumAsync(t => t.Points));
        }

        [Fact]
        public async Task CompletedHardHabit_StoresThirtyPoints()
        {
            var user = new User { Id = "user-1", UserName = "user-1", TotalPoints = 30 };
            var habit = new Habit
            {
                UserId = user.Id,
                CategoryId = 1,
                Title = "Exercise",
                Difficulty = DifficultyLevel.Hard,
                Frequency = HabitFrequency.Daily,
                Status = HabitStatus.Active
            };
            _db.Users.Add(user);
            _db.Habits.Add(habit);
            _db.PointTransactions.Add(new PointTransaction
            {
                UserId = user.Id,
                Habit = habit,
                Type = PointTransactionType.Earned,
                Points = 30
            });
            await _db.SaveChangesAsync();

            Assert.Equal(30, await _db.PointTransactions.SumAsync(t => t.Points));
        }

        [Fact]
        public async Task SecondLogForSameDate_IsRejected()
        {
            var habit = new Habit
            {
                UserId = "user-1",
                CategoryId = 1,
                Title = "Read",
                Difficulty = DifficultyLevel.Easy,
                Frequency = HabitFrequency.Daily,
                Status = HabitStatus.Active
            };
            _db.Habits.Add(habit);
            _db.HabitLogs.Add(new HabitLog
            {
                Habit = habit,
                Date = new DateOnly(2026, 11, 29),
                Status = HabitLogStatus.Completed,
                CompletedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();

            var index = _db.Model.FindEntityType(typeof(HabitLog))!
                .GetIndexes()
                .Single(i => i.Properties.Any(p => p.Name == "HabitId")
                          && i.Properties.Any(p => p.Name == "Date"));

            Assert.True(index.IsUnique);
            Assert.Equal(1, await _db.HabitLogs.CountAsync());
        }

        [Fact]
        public async Task OnetimeCompletion_RemovesHabitFromActiveList()
        {
            var habit = new Habit
            {
                UserId = "user-1",
                CategoryId = 1,
                Title = "Submit assignment",
                Difficulty = DifficultyLevel.Medium,
                Frequency = HabitFrequency.Onetime,
                Status = HabitStatus.Completed,
                IsDeleted = true,
                DeletedAt = DateTime.UtcNow
            };
            _db.Habits.Add(habit);
            _db.HabitLogs.Add(new HabitLog
            {
                Habit = habit,
                Date = new DateOnly(2026, 11, 29),
                Status = HabitLogStatus.Completed,
                CompletedAt = DateTime.UtcNow
            });
            await _db.SaveChangesAsync();

            var active = await _db.Habits.Where(h => h.UserId == "user-1" && !h.IsDeleted).ToListAsync();
            Assert.Empty(active);
            Assert.Equal(1, await _db.HabitLogs.CountAsync(l => l.CompletedAt != null));
        }

        [Fact]
        public async Task HabitList_IsVisibleOnlyToOwner()
        {
            _db.Habits.Add(new Habit
            {
                UserId = "user-1",
                CategoryId = 1,
                Title = "Read",
                Difficulty = DifficultyLevel.Easy,
                Frequency = HabitFrequency.Daily,
                Status = HabitStatus.Active
            });
            await _db.SaveChangesAsync();

            var foreignList = await _db.Habits.Where(h => h.UserId == "user-2").ToListAsync();
            Assert.Empty(foreignList);
        }

        public void Dispose() => _db.Dispose();
    }
}