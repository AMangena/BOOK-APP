using BookApp.Models;

namespace BookApp.Services;

public interface IBookService
{
    IReadOnlyList<Book> GetAllBooks();
    Book? GetBookById(int id);
}

public class BookService : IBookService
{
    // This is the list you'll edit to see changes propagate through the pipeline.
    private readonly List<Book> _books = new()
    {
        new Book { Id = 1, Title = "The Pragmatic Programmer", Author = "Hunt & Thomas", Year = 1999 },
        new Book { Id = 2, Title = "Clean Code",              Author = "Robert C. Martin", Year = 2008 },
        new Book { Id = 3, Title = "The Mythical Man-Month",  Author = "Fred Brooks",      Year = 1975 },
        new Book { Id = 4, Title = "Refactoring", Author = "Martin Fowler", Year = 1999 },
    };

    public IReadOnlyList<Book> GetAllBooks() => _books;

    public Book? GetBookById(int id) => _books.FirstOrDefault(b => b.Id == id);
}
