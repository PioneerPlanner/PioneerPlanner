
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using PioneerPlanner.Models;

namespace PioneerPlanner.Services
{
    public class CharacterService
    {
        private readonly string _saveFolder;
        private readonly string _saveFile;

        public CharacterService()
        {
            _saveFolder = Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "PioneerPlanner",
                "Saves");

            Directory.CreateDirectory(_saveFolder);

            _saveFile = Path.Combine(
                _saveFolder, "characters.json");
        }

        public List<Character> LoadCharacters()
        {
            if (!File.Exists(_saveFile))
                return new List<Character>();

            string json = File.ReadAllText(_saveFile);

            return JsonSerializer.Deserialize<List<Character>>(json)
                ?? new List<Character>();
        }

        public void SaveCharacters(List<Character> characters)
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true
            };

            string json = JsonSerializer.Serialize(
                characters, options);

            string tempFile = _saveFile + ".tmp";

            File.WriteAllText(tempFile, json);
            File.Move(tempFile, _saveFile, true);
        }

        public void AddCharacter(Character character)
        {
            var characters = LoadCharacters();

            characters.Add(character);

            SaveCharacters(characters);
        }

        public void DeleteCharacter(Guid id)
        {
            var characters = LoadCharacters();

            characters.RemoveAll(c => c.Id == id);

            SaveCharacters(characters);
        }

        public void UpdateCharacter(Character character)
        {
            var characters = LoadCharacters();

            int index = characters.FindIndex(
                c => c.Id == character.Id);

            if (index >= 0)
            {
                characters[index] = character;
                SaveCharacters(characters);
            }
        }
    }
}
