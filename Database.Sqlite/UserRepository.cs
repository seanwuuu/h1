using Database.Base.Models;
using Database.Base.Repositories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Database.Sqlite
{
    class UserRepository : RepositoryBase, IUserRepository
    {
        
        int IRepository<UserEntity>.Delete(UserEntity entity)
        {
            db.Entry(entity).State = System.Data.Entity.EntityState.Deleted;
            return db.SaveChanges();
        }

        List<UserEntity> IRepository<UserEntity>.FindAll(string keyword)
        {
           return db.Users.Where(x => x.UserName.Contains(keyword)).ToList();
        }

        UserEntity IRepository<UserEntity>.Get(int id)
        {
           return  db.Users.Find(id);
        }

        List<UserEntity> IRepository<UserEntity>.GetAll()
        {
            return db.Users.ToList();
        }

        int IRepository<UserEntity>.Insert(UserEntity entity)
        {
          db.Entry(entity).State = System.Data.Entity.EntityState.Added;
            return db.SaveChanges();
        }

        int IRepository<UserEntity>.SaveChanged()
        {
            return db.SaveChanges();
        }

        UserEntity IRepository<UserEntity>.Select(string keyword)
        {
            return db.Users.ToList().Find(x => x.Password == keyword);
        }

        int IRepository<UserEntity>.Update(UserEntity entity)
        {
            db.Entry(entity).State = System.Data.Entity.EntityState.Modified;
            return db.SaveChanges();
        }
    }
}
