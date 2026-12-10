using Esox.SharpAndRusty.EntityFrameworkCore.Extensions;
using Esox.SharpAndRusty.EntityFrameworkCore.Types;
using Esox.SharpAndRusty.Samples.LibraryAPI.Contexts;
using Esox.SharpAndRusty.Types;
using Microsoft.AspNetCore.Mvc;

namespace Esox.SharpAndRusty.Samples.LibraryAPI.Users
{
    [ApiController]
    [Route("api/users")]
    public class UserController(LibraryContext context) : Controller
    {



        [HttpGet]
        public IActionResult Index()
        {
            var users = context.Users.ToList();
            return Ok(users);
        }

        [HttpPost]
        public async Task<IActionResult> Create(
            [FromBody] CreateUserRequest request,
            CancellationToken cancellationToken)
        {
            var user = new User
            {
                Name = request.Name,
                Email = request.Email
            };
            context.Users.Add(user);

            var saveResult = await context.SaveChangesSafeAsync(cancellationToken);

            return saveResult.Match<IActionResult>(
                _ => CreatedAtAction(nameof(GetById), new { id = user.Id }, user),
                error => error.Kind switch
                {
                    DbErrorKind.ConstraintViolation or DbErrorKind.ConcurrencyConflict
                        => Conflict(new { error.Message }),
                    DbErrorKind.Timeout or DbErrorKind.ConnectionFailure
                        => StatusCode(StatusCodes.Status503ServiceUnavailable, new { error.Message }),
                    _ => StatusCode(StatusCodes.Status500InternalServerError, new { error.Message })
                });
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var user = await context.Users.SingleOrNoneAsync(u => u.Id == id);
            switch (user)
            {
                case Option<User>.Some some:
                    return Ok(some.Value);
                case Option<User>.None:
                    return NotFound();
                default:
                    throw new InvalidOperationException("Unexpected option type.");
            }
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateUserRequest request)
        {
            var user = await context.Users.SingleOrNoneAsync(u => u.Id == id);
            switch (user)
            {
                case Option<User>.Some some:
                    some.Value.Name = request.Name;
                    some.Value.Email = request.Email;
                    context.SaveChanges();
                    return NoContent();
                case Option<User>.None:
                    return NotFound();
                default:
                    throw new InvalidOperationException("Unexpected option type.");
            }
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var user = await context.Users.SingleOrNoneAsync(u => u.Id == id);
            switch (user)
            {
                case Option<User>.Some some:
                    context.Users.Remove(some.Value);
                    context.SaveChanges();
                    return NoContent();
                case Option<User>.None:
                    return NotFound();
                default:
                    throw new InvalidOperationException("Unexpected option type.");
            }
        }
    }
}
