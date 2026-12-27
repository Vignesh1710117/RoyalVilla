using AutoMapper;
using Azure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RoyalVilla_API.Models;
using RoyalVilla.DTO;
using System.Collections;
using System.Data.SqlTypes;
using RoyalVilla_API.Data;
using Asp.Versioning;
using System.Text;
using RoyalVilla_API.Services.IServices;
using Microsoft.Extensions.Caching.Distributed;
using System.Text.Json;
using StackExchange.Redis;

namespace RoyalVilla_API.Controllers.v2
{
    [ApiController]
    //[ApiExplorerSettings(GroupName = "v1")]

    [Route("api/v{version:apiVersion}/Villa")]
    [ApiVersion("2.0")]// if multiple we can have here get post...Not two gets...
    public class VillaController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly IMapper _mapper;
        private readonly IImageService _imageService;
        private readonly ILogger<VillaController> _logger;
        private readonly IDistributedCache _cache;
        public VillaController(ApplicationDbContext dbContext, IMapper mapper, IImageService imageService, ILogger<VillaController> logger, IDistributedCache cache)
        {
            _db = dbContext;
            _mapper = mapper;
            _imageService = imageService;
            _logger = logger;
            _cache = cache;
        }

        [HttpGet]
        //[Authorize]
        //[Route("/GetVillas")]
        [ProducesResponseType(typeof(ApiResponse<IEnumerable<VillaCacheResponse>>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status500InternalServerError)]
        public async Task<ActionResult<ApiResponse<IEnumerable<VillaDTO>>>> getVilla([FromQuery] string? filterby, [FromQuery] string? filterQuery,
            [FromQuery] string? sortBy, [FromQuery] string? sortOrder, [FromQuery] int page = 1, [FromQuery] int pageSize = 10, [FromQuery] bool? enablePagination = true)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 10;
            if (pageSize > 100) pageSize = 100;

            var cacheKey = $"VillaList:" +
                $"filterby={filterby?.Trim().ToLowerInvariant() ?? "all"}:" +
                $"filterQuery={filterQuery?.Trim().ToLowerInvariant() ?? "all"}:" +
                $"sortBy={sortBy?.Trim().ToLowerInvariant() ?? "default"}:" +
                $"sortOrder={sortOrder?.Trim().ToLowerInvariant() ?? "default"}:" +
                (enablePagination == true
                    ? $"page={page}:pageSize={pageSize}"
                    : "pagination=disabled");


            string? cacheData = null;
            try
            {
                cacheData = await _cache.GetStringAsync(cacheKey);
            }
            catch (RedisException ex)
            {
                _logger.LogError($"Redis error occurred while retrieving villa list from cache: {ex.Message}");

                // Optionally, you can return a specific error response or continue without caching
            }

            //private static readonly SemaphoreSlim _cacheLock = new SemaphoreSlim(1, 1); // Semaphore for cache locking

            if (cacheData != null)
            {
                var cachedVillaList = JsonSerializer.Deserialize<VillaCacheResponse>(cacheData);

                if (cachedVillaList != null)
                {
                    SetPaginationHeaders(cachedVillaList.CurrentPage, cachedVillaList.PageSize, cachedVillaList.TotalCount, cachedVillaList.TotalPages);

                    var cacheHitResponse = ApiResponse<IEnumerable<VillaDTO>>.Ok(cachedVillaList.Villas, "Retrieved successfully from cache");
                    return Ok(cacheHitResponse);
                }
            }


            var villaQuery = _db.Villa.AsQueryable();


            if (!string.IsNullOrEmpty(filterby) && !string.IsNullOrEmpty(filterQuery))
            {
                switch (filterby.ToLower())
                {
                    case "name":
                        villaQuery = villaQuery.Where(x => x.Name.ToLower().Contains(filterQuery.ToLower()));
                        break;
                    case "details":
                        villaQuery = villaQuery.Where(x => x.Details.ToLower().Contains(filterQuery.ToLower()));
                        break;
                    case "rate":
                        if (int.TryParse(filterQuery, out int rate))
                        {
                            villaQuery = villaQuery.Where(x => x.Rate == rate);
                        }
                        break;
                    case "sqft":
                        if (int.TryParse(filterQuery, out int sqft))
                        {
                            villaQuery = villaQuery.Where(x => x.Sqft == sqft);
                        }
                        break;
                    case "minrate":
                        if (int.TryParse(filterQuery, out int minrate))
                        {
                            villaQuery = villaQuery.Where(x => x.Rate >= minrate);
                        }
                        break;
                    case "maxrate":
                        if (int.TryParse(filterQuery, out int maxrate))
                        {
                            villaQuery = villaQuery.Where(x => x.Rate <= maxrate);
                        }
                        break;

                    case "occupancy":
                        if (int.TryParse(filterQuery, out int occupancy))
                        {
                            villaQuery = villaQuery.Where(x => x.Occupancy == occupancy);
                        }
                        break;
                }


            }

            //sorting logic
            if (!string.IsNullOrEmpty(sortBy))
            {
                var isDescending = sortOrder?.ToLower() == "desc";

                villaQuery = sortBy.ToLower() switch
                {
                    "name" => isDescending ? villaQuery.OrderByDescending(x => x.Name) : villaQuery.OrderBy(x => x.Name),
                    "rate" => isDescending ? villaQuery.OrderByDescending(x => x.Rate) : villaQuery.OrderBy(x => x.Rate),
                    "occupancy" => isDescending ? villaQuery.OrderByDescending(x => x.Occupancy) : villaQuery.OrderBy(x => x.Occupancy),
                    "sqft" => isDescending ? villaQuery.OrderByDescending(x => x.Sqft) : villaQuery.OrderBy(x => x.Sqft),
                    "id" => isDescending ? villaQuery.OrderByDescending(x => x.Id) : villaQuery.OrderBy(x => x.Id),
                    _ => villaQuery.OrderBy(x => x.Id)
                };
            }
            else
            {
                villaQuery = villaQuery.OrderBy(x => x.Name);
            }

            var Villa = new List<Villa>();
            if (enablePagination == true)
            {
                var skip = (page - 1) * pageSize;

                Villa = await villaQuery.Skip(skip).Take(pageSize).ToListAsync();
            }
            else
            {
                Villa = await villaQuery.ToListAsync();
            }

            var totalCount = await villaQuery.CountAsync();

            var totalPages = (int)Math.Ceiling((double)totalCount / pageSize);

            var responsePageSize = enablePagination == true
                ? pageSize
                : totalCount;

            var responseTotalPages = enablePagination == true
                ? totalPages
                : (totalCount > 0 ? 1 : 0);

            var responseCurrentPage = enablePagination == true ? page : 1;

            var dtoResponseVilla = _mapper.Map<List<VillaDTO>>(Villa);

            //
            var messageBuilder = new StringBuilder();
            messageBuilder.Append($"Successfully retrived {dtoResponseVilla.Count} ");
            messageBuilder.Append($"page {page} of {responseTotalPages}, {totalCount} total records");
            _logger.LogInformation($"Villa details retrieved successfully. Page: {page}, PageSize: {pageSize}, TotalCount: {totalCount}, TotalPages: {totalPages}");



            if (!string.IsNullOrEmpty(filterby) && !string.IsNullOrEmpty(filterQuery))
            {
                messageBuilder.Append($" filtered by {filterby}: '{filterQuery}'");
            }
            if (!string.IsNullOrEmpty(sortOrder))
            {
                messageBuilder.Append($" Sorted by {sortBy}: '{sortOrder?.ToLower() ?? "asc"}'");
            }

            //professional approach

            SetPaginationHeaders(responseCurrentPage, responsePageSize, totalCount, responseTotalPages);

            try
            {
                await _cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(new VillaCacheResponse
                {
                    Villas = dtoResponseVilla,
                    TotalCount = totalCount,
                    TotalPages = responseTotalPages,
                    CurrentPage = responseCurrentPage,
                    PageSize = responsePageSize
                }), new DistributedCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
                });
            }
            catch(RedisException ex)
            {
                _logger.LogError(ex,"Unable to store villa list in Redis.");
            }
           

            var response = ApiResponse<IEnumerable<VillaDTO>>.Ok(dtoResponseVilla, messageBuilder.ToString());
            _logger.LogInformation("Villa details retrieved successfully.");
            return Ok(response);
        }
        
        
        //helper
        private void SetPaginationHeaders(int currentPage,int pageSize,int totalCount,int totalPages)
        {

            Response.Headers.Append("X-pagination-CurrentPage", currentPage.ToString());
            Response.Headers.Append("X-pagination-PageSize", pageSize.ToString());
            Response.Headers.Append("X-pagination-totalCount", totalCount.ToString());
            Response.Headers.Append("X-pagination-totalPage", totalPages.ToString());
        }

        [HttpGet("{id:int}")]
        [ProducesResponseType(typeof(ApiResponse<VillaDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status500InternalServerError)]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
        public async Task<ActionResult<ApiResponse<VillaDTO>>> getVillaById(int id)
        {
            if (id < 0)
            {
                return BadRequest(ApiResponse<VillaDTO>.BadRequest("Bad Request", "Enter the Id greter than 0"));

                //return new ApiResponse<VillaDTO>
                //{
                //    Success = false,
                //    StatusCode = 400,
                //    Message = "Bad Request",
                //    Errors = "Enter a Id greater than O",
                //    Data = null //or _mapper.Map<VillaDTO>(Villa) for success
                //};
                //return BadRequest("Enter a Id greater than O");
            }

            var cacheKey = $"Villa_{id}";

            var cacheData = _cache.GetString(cacheKey);

            if (cacheData != null)
            {
                var cachedVilla = JsonSerializer.Deserialize<VillaDTO>(cacheData);
                return Ok(ApiResponse<VillaDTO>.Ok(cachedVilla, "Retrieved successfully from cache"));
            }

            var Villa = await _db.Villa.FirstOrDefaultAsync(x => x.Id == id);

            if (id == null)
            {
                return NotFound(ApiResponse<object>.NotFound($"Villa with ID {id} is not found"));
            }

            var JsonData = JsonSerializer.Serialize(_mapper.Map<VillaDTO>(Villa));
             
            await _cache.SetStringAsync(cacheKey, JsonData, new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            });

            var response = ApiResponse<VillaDTO>.Ok(_mapper.Map<VillaDTO>(Villa), "Retrived successfully");

            _logger.LogInformation("Villa details retrieved successfully for ID '{Id}'.", id);
            return Ok(response);
        }

        //[HttpGet("{id:int}/{name}")]
        //public string getVillaByAndName([FromQuery]int id, [FromQuery]string name)
        //{
        //    return "Got Villa " + id + " " + name;
        //} 

        [HttpPost]
        [Consumes("multipart/form-data")]
        [ProducesResponseType(typeof(ApiResponse<VillaDTO>), StatusCodes.Status201Created)]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status500InternalServerError)]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status502BadGateway)]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ApiResponse<VillaDTO>>> CreateVilla([FromForm] VillaCreateDTO villaDTO)
        {
            try
            {
                if (villaDTO == null)
                {
                    _logger.LogError("Villa data is required for creation.");
                    return BadRequest(ApiResponse<object>.BadRequest("Villa data is required"));
                }

                var duplicateVilla = await _db.Villa.FirstOrDefaultAsync(u => u.Name.ToLower() == villaDTO.Name.ToLower());

                if (duplicateVilla != null)
                {
                    _logger.LogError($"Villa with name '{villaDTO.Name}' already exists.");
                    return Conflict(ApiResponse<object>.Conflict($"Villa with name {villaDTO.Name} is already exist"));
                    //return Conflict($"Villa with name {villaDTO.Name} is already exist");
                }

                //Villa villa = new Villa
                //{
                //    Name = villaDTO.Name,
                //    Details = villaDTO.Details,
                //    Rate = villaDTO.Rate,
                //    Sqft = villaDTO.Sqft,
                //    Occupancy = villaDTO.Occupancy,
                //    CreatedDate = DateTime.Now,

                //}; instead if this

                Villa villa = _mapper.Map<Villa>(villaDTO);


                if (villaDTO.Image != null)
                {
                    if (!_imageService.ValidateImage(villaDTO.Image))
                    {
                        _logger.LogError("Invalid image file format. Allowed formats are .jpg, .jpeg, .png.");
                        return BadRequest(ApiResponse<object>.BadRequest("Invalid image file. Allowed format .jpg, .jpeg, .png"));
                    }

                    villa.ImageUrl = await _imageService.UploadImageAsync(villaDTO.Image);
                }
                await _db.Villa.AddAsync(villa);

                await _db.SaveChangesAsync();

                var response = ApiResponse<VillaDTO>.CreatedAt(_mapper.Map<VillaDTO>(villa), "Villa created successfully");
                _logger.LogInformation("Villa created successfully with ID '{Id}'.", villa.Id);
                return CreatedAtAction(nameof(getVillaById), new { id = villa.Id }, response);
            }
            catch (Exception ex)
            {
                _logger.LogError($"An error occurred while creating a Villa: {ex.Message}");
                var errorResponse = ApiResponse<object>.Error(500, $"An error occurred while creating a Villa", ex.Message);
                return StatusCode(500, errorResponse);
                //return StatusCode(StatusCodes.Status500InternalServerError, $"An error occured while creating a Villa : {ex.Message}");
            }
        }

        [HttpPut("{id:int}")]
        [Consumes("multipart/form-data")]
        [ProducesResponseType(typeof(ApiResponse<VillaDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status500InternalServerError)]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status502BadGateway)]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
        public async Task<ActionResult<ApiResponse<VillaDTO>>> UpdateVilla(int id, [FromForm] VillaUpdateDTO villaUpdateDTO)
        {

            if (villaUpdateDTO == null)
            {
                _logger.LogError("Villa data is required for update.");
                return BadRequest(ApiResponse<object>.BadRequest("Villa data is required"));
            }

            if (id != villaUpdateDTO.Id)
            {
                _logger.LogError("Villa Id in the URL does not match the villa ID in request body.");
                return BadRequest(ApiResponse<object>.BadRequest("Villa Id in the URL does not match the villa ID in request body"));
            }
            if (villaUpdateDTO.Image != null && !_imageService.ValidateImage(villaUpdateDTO.Image))
            {
                _logger.LogError("Invalid image file format. Allowed formats are .jpg, .jpeg, .png.");
                return BadRequest(ApiResponse<object>.BadRequest("Invalid image file. Allowed format .jpg, .jpeg, .png"));
            }
            var existingVilla = await _db.Villa.FirstOrDefaultAsync(x => x.Id == id);

            if (existingVilla == null)
            {
                _logger.LogError("Villa with ID {Id} is not found.", id);
                return NotFound(ApiResponse<object>.NotFound($"Villa with ID {id} is not found"));
            }

            var duplicateVilla = await _db.Villa.FirstOrDefaultAsync(u => u.Name.ToLower() == villaUpdateDTO.Name.ToLower() && u.Id != villaUpdateDTO.Id);

            if (duplicateVilla != null)
            {
                _logger.LogError($"Villa with name '{villaUpdateDTO.Name}' already exists.");
                return Conflict(ApiResponse<object>.Conflict($"Villa with name {villaUpdateDTO.Name} is already exist"));
            }

            var OldImageUrl = existingVilla.ImageUrl;

            if (villaUpdateDTO.Image != null)
            {
                existingVilla.ImageUrl = await _imageService.UploadImageAsync(villaUpdateDTO.Image);
                villaUpdateDTO.ImageUrl = existingVilla.ImageUrl;

                if (!string.IsNullOrEmpty(OldImageUrl) && OldImageUrl != existingVilla.ImageUrl)
                {
                    await _imageService.DeleteImageAsync(OldImageUrl);
                }
            }

            _mapper.Map(villaUpdateDTO, existingVilla); // take from villaDTO request to put in existingvilla
            existingVilla.UpdatedDate = DateTime.Now;

            await _db.SaveChangesAsync();

            var response = ApiResponse<VillaDTO>.Ok(_mapper.Map<VillaDTO>(existingVilla), "Villa updated successfully");
            _logger.LogInformation("Villa updated successfully with ID '{Id}'.", existingVilla.Id);
            return Ok(response);
        }

        [HttpDelete("{id:int}")]
        [ProducesResponseType(typeof(ApiResponse<VillaDTO>), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status500InternalServerError)]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
        [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status204NoContent)]
        public async Task<ActionResult<ApiResponse<object>>> DeleteVilla(int id)
        {
            try
            {
                var existingVilla = await _db.Villa.FirstOrDefaultAsync(x => x.Id == id);

                if (existingVilla == null)
                {
                    _logger.LogError($"Villa with ID {id} does not exist.");
                    return NotFound(ApiResponse<object>.NotFound($"Villa was not exist"));
                }


                if (!string.IsNullOrEmpty(existingVilla.ImageUrl))
                {
                    await _imageService.DeleteImageAsync(existingVilla.ImageUrl);
                }

                _db.Villa.Remove(existingVilla);

                await _db.SaveChangesAsync();
                _logger.LogInformation("Villa deleted successfully with ID '{Id}'.", id);
                return NoContent();
            }
            catch (Exception ex)
            {
                _logger.LogError($"An error occurred while deleting a Villa: {ex.Message}");
                var errorResponse = ApiResponse<object>.Error(500, $"An error occurred while deleting a Villa", ex.Message);
                return StatusCode(500, errorResponse);
            }
        }
    }
}
