using BookApp.Services;
using Xunit;

namespace BookApp.Tests;

public class BookServiceTests
{
    [Fact]
    public void GetAllBooks_ReturnsTheSeededBooks()
    {
        // Arrange
        var service = new BookService();

        // Act
        var books = service.GetAllBooks();

        // Assert — if you add a book to BookService, update this number.
        Assert.Equal(3, books.Count);
    }

    [Fact]
    public void GetBookById_ReturnsCorrectBook_WhenItExists()
    {
        var service = new BookService();

        var book = service.GetBookById(2);

        Assert.NotNull(book);
        Assert.Equal("Clean Code", book!.Title);
    }

    [Fact]
    public void GetBookById_ReturnsNull_WhenBookDoesNotExist()
    {
        var service = new BookService();

        var book = service.GetBookById(999);

        Assert.Null(book);
    }
}
