using BookLibrary.Data;
using BookLibrary.Models;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BookLibrary.Services
{
    public class BookRepository
    {
        private readonly BookDbContext _db;

        public BookRepository(BookDbContext db)
        {
            _db = db;
            _db.Database.EnsureCreated();
        }

        public async Task<List<Book>> GetAllAsync(string? search = null)
        {
            var query = _db.Books.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.ToLower();
                query = query.Where(b =>
                    b.Title.ToLower().Contains(search) ||
                    b.Author.ToLower().Contains(search) ||
                    (b.ISBN != null && b.ISBN.Contains(search)) ||
                    b.Publisher.ToLower().Contains(search));
            }

            return await query.OrderBy(b => b.Title).ToListAsync();
        }

        public async Task<Book?> GetByIsbnAsync(string isbn)
        {
            if (string.IsNullOrEmpty(isbn)) return null;
            return await _db.Books.FirstOrDefaultAsync(b => b.ISBN == isbn);
        }

        public async Task AddAsync(Book book)
        {
            _db.Books.Add(book);
            await _db.SaveChangesAsync();
        }

        public async Task UpdateAsync(Book book)
        {
            _db.Books.Update(book);
            await _db.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var book = await _db.Books.FindAsync(id);
            if (book != null)
            {
                _db.Books.Remove(book);
                await _db.SaveChangesAsync();
            }
        }

        public async Task<int> CountAsync() => await _db.Books.CountAsync();
    }
}
