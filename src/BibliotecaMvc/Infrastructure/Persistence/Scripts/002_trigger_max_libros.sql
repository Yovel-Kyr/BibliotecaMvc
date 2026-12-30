CREATE OR ALTER TRIGGER dbo.TR_Libros_MaxPorAutor ON dbo.Libros
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM dbo.Libros l
        INNER JOIN (SELECT DISTINCT AutorId FROM inserted) i ON l.AutorId = i.AutorId
        WHERE l.Estado <> 2
        GROUP BY l.AutorId
        HAVING COUNT(*) > 5
    )
    BEGIN
        RAISERROR ('Se ha superado el máximo permitido de 5 libros por autor.', 16, 1);
        ROLLBACK TRANSACTION;
    END
END
