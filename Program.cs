using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace DuplicateFileFinder
{
    class Program
    {
        // Video file extensions to include
        private static readonly HashSet<string> VideoExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".mp4", ".avi", ".mkv", ".mov", ".wmv", ".flv", ".webm", ".mpg", ".mpeg", ".3gp", ".ts"
        };

        static void Main(string[] args)
        {
            Console.WriteLine("Duplicate File Finder");
            Console.WriteLine("====================");

            // Get directory path from user
            Console.Write("Enter the directory to scan for duplicates: ");
            string directoryPath = Console.ReadLine();

            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                Console.WriteLine("Invalid directory path.");
                return;
            }

            if (!Directory.Exists(directoryPath))
            {
                Console.WriteLine($"Directory does not exist: {directoryPath}");
                return;
            }

            // Get search option from user
            Console.WriteLine("\nSelect search method:");
            Console.WriteLine("1. Search by name and size (default)");
            Console.WriteLine("2. Search by xxhash");
            Console.Write("Enter your choice (1 or 2): ");
            string choice = Console.ReadLine();
            
            try
            {
                List<FileInfo> duplicates;
                if (choice == "2")
                {
                    // Scan for duplicates using xxhash method
                    duplicates = FindDuplicateFilesByXxHash(directoryPath);
                }
                else
                {
                    // Scan for duplicates and move them to recycle bin (default behavior)
                    duplicates = FindDuplicateFiles(directoryPath);
                }

                if (duplicates.Count == 0)
                {
                    Console.WriteLine("No duplicate files found.");
                    return;
                }
                else {
                    foreach (FileInfo file in duplicates) 
                    Console.WriteLine($"\n[Found] {file.FullName}: {file.Length / 1024 / 1024} MB");

                }

                Console.WriteLine($"Found {duplicates.Count} duplicate files.");
                Console.WriteLine("press any key to Move duplicates to recycle bin...");
                Console.ReadKey(  );

                int movedCount = 0;
                foreach (var file in duplicates)
                {
                    try
                    {
                        // Move file to recycle bin - using File.Delete for now as alternative approach
                        //File.Delete(file.FullName);
                        FileOperationAPIWrapper.MoveToRecycleBin(file.FullName);
                        Console.WriteLine($"Moved: {file.FullName}");
                        movedCount++;
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Failed to move {file.FullName}: {ex.Message}");
                    }
                }

                Console.WriteLine($"Successfully moved {movedCount} duplicate files to recycle bin.");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"An error occurred: {ex.Message}");
            }

            Console.WriteLine("Press any key to exit...");
            Console.ReadKey();
        }

        private static List<FileInfo> FindDuplicateFiles(string directoryPath)
        {
            var fileHashes = new Dictionary<string, List<FileInfo>>();
            var duplicates = new List<FileInfo>();

            // Get all video files recursively
            var videoFiles = Directory.GetFiles(directoryPath, "*", SearchOption.AllDirectories)
                .Where(file => VideoExtensions.Contains(Path.GetExtension(file)))
                .Select(f => new FileInfo(f));

            Console.WriteLine("Scanning for duplicate files...");
            int totalFiles = videoFiles.Count();
            int processedFiles = 0;

            // Process files in parallel to improve performance
            var tasks = new List<Task>();
            
            foreach (var file in videoFiles)
            {
                var task = Task.Run(() =>
                {
                    try
                    {
                        // Calculate hash of the file
                        string hash = Path.GetFileNameWithoutExtension(file.Name) + file.Length; //GetFastHash(file.FullName);

                        lock (fileHashes)
                        {
                            // Group by hash value
                            if (!fileHashes.ContainsKey(hash))
                            {
                                fileHashes[hash] = new List<FileInfo>();
                            }

                            fileHashes[hash].Add(file);
                            
                            processedFiles++;
                            Console.SetCursorPosition(0, Console.CursorTop);
                            Console.Write($"Scanning: {processedFiles}/{totalFiles} files");

                            // If we found more than one file with the same hash, they are duplicates
                            if (fileHashes[hash].Count > 1)
                            {
                                // Add all but the first occurrence to duplicates list
                                for (int i = 1; i < fileHashes[hash].Count; i++)
                                {
                                    lock (duplicates)
                                    {
                                        duplicates.Add(fileHashes[hash][i]);
                                        
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"\nError processing {file.FullName}: {ex.Message}");
                    }
                });
                
                tasks.Add(task);
            }

            Task.WaitAll(tasks.ToArray());

            Console.WriteLine("\nScan completed.");
            return duplicates;
        }

        private static List<FileInfo> FindDuplicateFilesByXxHash(string directoryPath)
        {
            var fileHashes = new Dictionary<string, List<FileInfo>>();
            var duplicates = new List<FileInfo>();

            // Get all video files recursively
            var videoFiles = Directory.GetFiles(directoryPath, "*", SearchOption.AllDirectories)
                .Where(file => VideoExtensions.Contains(Path.GetExtension(file)))
                .Select(f => new FileInfo(f));

            Console.WriteLine("Scanning for duplicate files by xxhash...");
            int totalFiles = videoFiles.Count();
            int processedFiles = 0;

            // Process files in parallel to improve performance
            var tasks = new List<Task>();
            
            foreach (var file in videoFiles)
            {
                var task = Task.Run(() =>
                {
                    try
                    {
                        // Calculate xxhash of the file using a simple approach - we'll use SHA256 as proxy for now since xxhash is not built-in
                        string hash = GetFastHash(file.FullName);

                        lock (fileHashes)
                        {
                            // Group by hash value
                            if (!fileHashes.ContainsKey(hash))
                            {
                                fileHashes[hash] = new List<FileInfo>();
                            }

                            fileHashes[hash].Add(file);
                            
                            processedFiles++;
                            Console.SetCursorPosition(0, Console.CursorTop);
                            Console.Write($"Scanning: {processedFiles}/{totalFiles} files");

                            // If we found more than one file with the same hash, they are duplicates
                            if (fileHashes[hash].Count > 1)
                            {
                                // Add all but the first occurrence to duplicates list
                                for (int i = 1; i < fileHashes[hash].Count; i++)
                                {
                                    lock (duplicates)
                                    {
                                        duplicates.Add(fileHashes[hash][i]);
                                    }
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"\nError processing {file.FullName}: {ex.Message}");
                    }
                });
                
                tasks.Add(task);
            }

            Task.WaitAll(tasks.ToArray());

            Console.WriteLine("\nScan completed.");
            return duplicates;
        }

        private static string ComputeFileHash(string filePath)
        {
            using (var sha256 = SHA256.Create())
            {
                using (var stream = File.OpenRead(filePath))
                {
                    byte[] hashBytes = sha256.ComputeHash(stream);
                    return Convert.ToBase64String(hashBytes);
                }
            }
        }
        public static string GetFastHash(string filePath)
        {
            using var stream = File.OpenRead(filePath);
            byte[] hashBytes = SHA256.HashData(stream);
            return Convert.ToHexString(hashBytes);
        }
        //public static string GetFileInfo(string filePath)
        //{
        //    return new FileInfo(filePath).FullName;
        //}
    }
}